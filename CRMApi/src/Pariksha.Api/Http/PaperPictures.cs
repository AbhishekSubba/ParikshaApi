using Microsoft.Extensions.FileProviders;
using Microsoft.AspNetCore.StaticFiles;
using Pariksha.Domain.Content;

namespace Pariksha.Api.Http;

/// <summary>
/// Serves the pictures of the questions of earlier papers, from the folder in Papers:Folder (default: "papers" beside the API).
/// Open to everyone on purpose: visitors take previous-year papers without signing in, and an img tag cannot send a token. A picture
/// holds only the question. Its name is a hash, so the address does not say which question it is, and folders cannot be listed. Never point the
/// setting at a folder with pictures that show answers.
/// </summary>
public static class PaperPictures
{
    public static void UsePaperPictures(this WebApplication app)
    {
        var folder = Path.GetFullPath(app.Configuration["Papers:Folder"] is { Length: > 0 } set ? set : "papers", app.Environment.ContentRootPath);
        if (!Directory.Exists(folder))
        {
            app.Logger.LogInformation("No folder of paper pictures at {Folder}. Questions with such a picture will not show it.", folder);
            return;
        }

        // Only .webp: any other file that lands in the folder is not served.
        var types = new FileExtensionContentTypeProvider(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { [".webp"] = "image/webp" });
        app.UseStaticFiles(new StaticFileOptions
        {
            FileProvider = new PhysicalFileProvider(folder),
            RequestPath = PictureLinks.OwnPrefix,
            ContentTypeProvider = types,
            ServeUnknownFileTypes = false,
            OnPrepareResponse = context =>
            {
                // The name changes when the picture does, so a browser may keep it for good.
                context.Context.Response.Headers.CacheControl = "public,max-age=31536000,immutable";
                context.Context.Response.Headers.XContentTypeOptions = "nosniff";
            },
        });
    }
}
