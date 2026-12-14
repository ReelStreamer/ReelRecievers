using ReelReciever.Core.Bibliotheek;
using ReelReciever.Core.Intro;
using ReelReciever.Core.Nzb;
using System;
using System.IO;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;

namespace JellyfinReelReciever.Web;

/// <summary>Zet het wachtscherm-script in de webpagina van Jellyfin, zonder diens bestanden te wijzigen.</summary>
public class ScriptInvoegen : IStartupFilter
{
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Use(async (context, volgende) =>
        {
            var pad = context.Request.Path.Value ?? string.Empty;
            if (!pad.EndsWith("/web/", StringComparison.OrdinalIgnoreCase) && !pad.EndsWith("/web/index.html", StringComparison.OrdinalIgnoreCase))
            {
                await volgende().ConfigureAwait(false);
                return;
            }

            // Zonder compressie en zonder "niet gewijzigd", anders valt er niets aan te passen.
            context.Request.Headers.Remove("Accept-Encoding");
            context.Request.Headers.Remove("If-None-Match");
            context.Request.Headers.Remove("If-Modified-Since");
            context.Request.Headers.Remove("Range");
            var echt = context.Response.Body;
            using var buffer = new MemoryStream();
            context.Response.Body = buffer;
            try
            {
                await volgende().ConfigureAwait(false);
            }
            finally
            {
                context.Response.Body = echt;
            }

            var inhoud = buffer.ToArray();
            if (context.Response.StatusCode == StatusCodes.Status200OK && inhoud.Length > 0)
            {
                inhoud = Encoding.UTF8.GetBytes(Voeg(Encoding.UTF8.GetString(inhoud)));
                context.Response.ContentLength = inhoud.Length;
                context.Response.Headers.Remove("ETag");
                context.Response.Headers.Remove("Last-Modified");
                context.Response.Headers.CacheControl = "no-cache";
            }

            if (inhoud.Length > 0) await echt.WriteAsync(inhoud).ConfigureAwait(false);
        });
        next(app);
    };

    public static string Voeg(string html)
    {
        const string Regel = "<script defer src=\"../JellyfinReelReciever/wacht.js\"></script>";
        var i = html.LastIndexOf("</body>", StringComparison.OrdinalIgnoreCase);
        return i < 0 || html.Contains(Regel, StringComparison.Ordinal) ? html : html.Insert(i, Regel);
    }
}
