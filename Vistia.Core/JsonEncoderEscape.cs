using System.Text;

namespace Vistia.Core;

/// <summary>Escapador JSON mínimo para los contratos del visor.</summary>
public static class JsonEncoderEscape
{
    public static string Escape(string? texto)
    {
        if (texto == null) return "\"\"";
        var sb = new StringBuilder(texto.Length + 8);
        sb.Append('"');
        foreach (char c in texto)
        {
            switch (c)
            {
                case '"': sb.Append("\\\""); break;
                case '\\': sb.Append("\\\\"); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': sb.Append("\\r"); break;
                case '\t': sb.Append("\\t"); break;
                default:
                    if (c < 32) sb.Append("\\u").Append(((int)c).ToString("x4"));
                    else sb.Append(c);
                    break;
            }
        }
        sb.Append('"');
        return sb.ToString();
    }
}
