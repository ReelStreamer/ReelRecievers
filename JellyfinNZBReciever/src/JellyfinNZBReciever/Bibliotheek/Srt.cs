using System.Linq;
using System.Text;

namespace JellyfinNZBReciever.Bibliotheek;

public static class Srt
{
    /// <summary>WebVTT naar SubRip: alleen blokken met een tijdregel, genummerd en met komma's.</summary>
    public static string VanVtt(string vtt)
    {
        var uit = new StringBuilder();
        var nr = 0;
        foreach (var blok in vtt.Replace("\r\n", "\n").Split("\n\n"))
        {
            var regels = blok.Trim('\n').Split('\n').SkipWhile(r => !r.Contains("-->")).ToArray();
            if (regels.Length < 2) continue;
            var tijden = regels[0].Split("-->");
            uit.Append(++nr).Append('\n').Append(Tijd(tijden[0])).Append(" --> ").Append(Tijd(tijden[1])).Append('\n');
            uit.AppendJoin('\n', regels.Skip(1)).Append("\n\n");
        }

        return uit.ToString();
    }

    // "01:02.500 align:start" -> "00:01:02,500"
    private static string Tijd(string deel)
    {
        var t = deel.Trim().Split(' ')[0].Replace('.', ',');
        return t.Count(c => c == ':') == 1 ? "00:" + t : t;
    }
}
