using NSubstitute;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Application.Dtos;
using Pariksha.Application.Services;
using Pariksha.Domain.Identity;

namespace Pariksha.Application.Tests;

public sealed class GuestServiceTests
{
    private static readonly ClientInfo Client = new("203.0.113.7", "TestBrowser/1.0");
    private static readonly byte[] FreshHash = [9];
    private static readonly byte[] SentHash = [1];
    private static readonly Guid Visitor = Guid.NewGuid();

    private readonly IGuestRepository _guests = Substitute.For<IGuestRepository>();
    private readonly ITenantContext _platform = Substitute.For<ITenantContext>();
    private readonly ITokenService _tokens = Substitute.For<ITokenService>();
    private readonly FakeClock _clock = new();
    private readonly GuestService _service;

    public GuestServiceTests()
    {
        _platform.TenantId.Returns(TestData.TenantId);
        _tokens.CreateRefreshToken().Returns(new RefreshTokenIssue("fresh-key", FreshHash, _clock.UtcNow.AddDays(30)));
        _tokens.HashRefreshToken(Arg.Any<string>()).Returns(SentHash);
        _tokens.CreateAccessToken(Arg.Any<UserAccount>()).Returns(new AccessTokenResult("guest.jwt", _clock.UtcNow.AddMinutes(15)));
        _service = new GuestService(_guests, _platform, _tokens, _clock);
    }

    private void DatabaseSays(bool isNew, int used) =>
        _guests.OpenAsync(default, default, default, default!, default, default, default)
            .ReturnsForAnyArgs(new GuestRecord { UserId = Visitor, IsNew = isNew, Used = used, PaperLimit = 5 });

    [Fact]
    public async Task A_new_browser_gets_a_key_and_a_token_that_is_only_a_guest()
    {
        DatabaseSays(isNew: true, used: 0);

        var result = await _service.OpenAsync(null, Client, CancellationToken.None);

        Assert.Equal("fresh-key", result.Value.Key);
        Assert.Equal((0, 5), (result.Value.Used, result.Value.Limit));
        _tokens.Received(1).CreateAccessToken(Arg.Is<UserAccount>(account => account.Id == Visitor && account.Role == Roles.Guest && account.TenantId == TestData.TenantId));
        await _guests.Received(1).OpenAsync(TestData.TenantId, null, Arg.Any<Guid>(), FreshHash, "203.0.113.7", _clock.UtcNow, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_browser_that_comes_back_keeps_its_key_and_its_count()
    {
        DatabaseSays(isNew: false, used: 4);

        var result = await _service.OpenAsync(new GuestSessionRequest { Key = " my-key " }, Client, CancellationToken.None);

        Assert.Equal("my-key", result.Value.Key);
        Assert.Equal(4, result.Value.Used);
        await _guests.Received(1).OpenAsync(TestData.TenantId, SentHash, Arg.Any<Guid>(), FreshHash, Arg.Any<string?>(), _clock.UtcNow, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_key_nobody_made_gives_a_new_visitor_with_a_new_key()
    {
        DatabaseSays(isNew: true, used: 0);

        var result = await _service.OpenAsync(new GuestSessionRequest { Key = "made-up" }, Client, CancellationToken.None);

        Assert.Equal("fresh-key", result.Value.Key);
    }

    [Fact]
    public async Task A_key_that_is_far_too_long_is_not_even_looked_up()
    {
        DatabaseSays(isNew: true, used: 0);

        await _service.OpenAsync(new GuestSessionRequest { Key = new string('x', 5000) }, Client, CancellationToken.None);

        _tokens.DidNotReceiveWithAnyArgs().HashRefreshToken(default!);
    }
}
