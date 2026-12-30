using NSubstitute;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Dtos;
using Pariksha.Application.Services;
using Pariksha.Domain.Identity;
using Pariksha.Domain.Platform;

namespace Pariksha.Application.Tests;

public sealed class PlatformAdminServiceTests
{
    private readonly IPlatformAdminRepository _items = Substitute.For<IPlatformAdminRepository>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly FakeClock _clock = new();
    private readonly PlatformAdminService _service;

    public PlatformAdminServiceTests()
    {
        _currentUser.TenantId.Returns(TestData.TenantId);
        _currentUser.Role.Returns(Roles.SuperAdmin);
        _service = new PlatformAdminService(_items, _currentUser, _clock);
    }

    [Theory]
    [InlineData(Roles.Admin)]
    [InlineData(Roles.Teacher)]
    [InlineData(Roles.Student)]
    [InlineData(Roles.Guest)]
    [InlineData(null)]
    public async Task Nobody_but_the_super_admin_gets_in(string? role)
    {
        _currentUser.Role.Returns(role);

        Assert.Equal("FORBIDDEN", (await _service.GetOverviewAsync(CancellationToken.None)).Error.Code);
        Assert.Equal("FORBIDDEN", (await _service.ListAsync("people", new PlatformItemsQuery(), CancellationToken.None)).Error.Code);
        Assert.Equal("FORBIDDEN", (await _service.DeleteAsync("people", Guid.NewGuid(), CancellationToken.None)).Error.Code);
        Assert.Equal("FORBIDDEN", (await _service.RestoreAsync("people", Guid.NewGuid(), CancellationToken.None)).Error.Code);
        Assert.Empty(_items.ReceivedCalls());
    }

    [Theory]
    [InlineData("ok", null)]
    [InlineData("not_found", "ITEM_NOT_FOUND")]
    [InlineData("protected", "ITEM_PROTECTED")]
    [InlineData("unknown_kind", "VALIDATION_FAILED")]
    public async Task What_the_database_says_about_a_delete_is_passed_on(string code, string? error)
    {
        var id = Guid.NewGuid();
        _items.DeleteAsync(TestData.TenantId, "tests", id, _clock.UtcNow, Arg.Any<CancellationToken>()).Returns(code);

        var result = await _service.DeleteAsync("tests", id, CancellationToken.None);

        Assert.Equal(error is null, result.IsSuccess);
        if (error is not null)
        {
            Assert.Equal(error, result.Error.Code);
        }
    }

    [Fact]
    public async Task A_restore_that_clashes_is_reported()
    {
        _items.RestoreAsync(default, default!, default, default).ReturnsForAnyArgs("conflict");

        Assert.Equal("RESTORE_CONFLICT", (await _service.RestoreAsync("people", Guid.NewGuid(), CancellationToken.None)).Error.Code);
    }

    [Fact]
    public async Task People_come_with_the_role_names_of_the_app_and_a_super_admin_cannot_be_deleted()
    {
        IReadOnlyList<PlatformItemRecord> rows =
        [
            new() { Id = Guid.NewGuid(), Title = "Boss", Tag = Roles.SuperAdmin, TotalCount = 2 },
            new() { Id = Guid.NewGuid(), Title = "Rajesh", Tag = Roles.Teacher, TotalCount = 2 },
        ];
        _items.ListAsync(TestData.TenantId, "people", "raj", false, Arg.Is<int>(offset => offset == 0), Arg.Is<int>(limit => limit > 0), Arg.Any<CancellationToken>()).Returns(rows);

        var result = await _service.ListAsync("people", new PlatformItemsQuery { Search = " raj " }, CancellationToken.None);

        Assert.Equal(2, result.Value.Total);
        Assert.Equal(["superadmin", "teacher"], result.Value.Items.Select(item => item.Tag));
        Assert.Equal([false, true], result.Value.Items.Select(item => item.CanDelete));
    }

    [Fact]
    public async Task A_kind_that_does_not_exist_is_refused()
    {
        Assert.Equal("VALIDATION_FAILED", (await _service.ListAsync("receipts", new PlatformItemsQuery(), CancellationToken.None)).Error.Code);
    }
}
