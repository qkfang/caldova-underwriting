using System.Net;
using CaldovaUnderwriting.App.Services;

namespace CaldovaUnderwriting.App.Api;

/// <summary>
/// Serves the letters the correspondence system generated (from the workbench
/// or an agent's comms_generateLetter call) as printable HTML pages.
/// </summary>
public static class LettersApi
{
    public static void MapLetterEndpoints(this WebApplication app)
    {
        app.MapGet("/letters/{id}", (string id, CaseStateStore store) =>
        {
            var letter = store.Letter(id);
            if (letter is null)
                return Results.Content(Page("Letter not found",
                    "<p>This letter isn't in memory any more (the app restarted or the case was run again). Run the case in the <a href=\"/workbench\">Underwriting Workbench</a> to generate it.</p>"),
                    "text/html; charset=utf-8", statusCode: 404);
            return Results.Content(Page(letter.Title, MarkdownApi.ToHtml(letter.Markdown)), "text/html; charset=utf-8");
        });
    }

    private static string Page(string title, string bodyHtml) => $$"""
        <!DOCTYPE html>
        <html lang="en-AU">
        <head>
          <meta charset="utf-8" />
          <meta name="viewport" content="width=device-width, initial-scale=1" />
          <title>{{WebUtility.HtmlEncode(title)}} — Caldova Life</title>
          <style>
            body { font-family: Inter, "Segoe UI", system-ui, sans-serif; background: #eef2f6; color: #1d2939; margin: 0; padding: 2rem 1rem; }
            .sheet { max-width: 760px; margin: 0 auto; background: #fff; border-radius: 12px; box-shadow: 0 10px 30px rgba(16,38,72,.12); padding: 2.4rem 2.8rem; line-height: 1.55; }
            .bar { max-width: 760px; margin: 0 auto 0.8rem; display: flex; justify-content: space-between; font-size: .85rem; }
            .bar a, .bar button { color: #0f3b63; background: none; border: none; cursor: pointer; font: inherit; text-decoration: underline; }
            h2 { color: #0f2a44; margin-top: 1.2rem; } h3 { color: #0f2a44; margin-bottom: .3rem; }
            table { border-collapse: collapse; width: 100%; margin: .6rem 0 1rem; font-size: .92rem; }
            th, td { border-bottom: 1px solid #e4e7ec; padding: .45rem .5rem; text-align: left; vertical-align: top; }
            th { background: #f6f8fb; font-size: .78rem; text-transform: uppercase; letter-spacing: .05em; color: #475467; }
            em { color: #667085; }
            @media print { body { background: #fff; padding: 0; } .bar { display: none; } .sheet { box-shadow: none; } }
          </style>
        </head>
        <body>
          <div class="bar"><a href="/workbench">← Underwriting Workbench</a><button onclick="window.print()">Print</button></div>
          <div class="sheet">{{bodyHtml}}</div>
        </body>
        </html>
        """;
}
