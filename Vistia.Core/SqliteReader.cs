using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace Vistia.Core;

/// <summary>Lectura SQLite limitada y de solo lectura, sin modificar la base.</summary>
public static class SqliteReader
{
    private const int LimiteFilas = 100;
    private const int LimiteColumnas = 128;

    private sealed record Tabla(int Indice, string Nombre);

    public static string Resumen(string ruta, string tema, string nombre, string ext)
    {
        var tablas = LeerTablas(ruta).Select(t => new { i = t.Indice, n = t.Nombre }).ToArray();
        return JsonSerializer.Serialize(new { modo = "sqlite", tema, nombre, ext, tablas });
    }

    public static string LeerTabla(string ruta, int indice, int offset)
    {
        var tablas = LeerTablas(ruta);
        if (indice < 0 || indice >= tablas.Count) throw new ArgumentOutOfRangeException(nameof(indice));
        offset = Math.Max(0, offset);
        string nombre = tablas[indice].Nombre;
        using var conexion = Abrir(ruta);
        long total;
        using (var contar = conexion.CreateCommand())
        {
            contar.CommandText = "SELECT COUNT(*) FROM " + Citar(nombre);
            total = Convert.ToInt64(contar.ExecuteScalar(), CultureInfo.InvariantCulture);
        }

        var columnas = new List<string>();
        var filas = new List<string?[]>();
        using var cmd = conexion.CreateCommand();
        cmd.CommandText = "SELECT * FROM " + Citar(nombre) + " LIMIT $limite OFFSET $inicio";
        cmd.Parameters.AddWithValue("$limite", LimiteFilas);
        cmd.Parameters.AddWithValue("$inicio", offset);
        using var lector = cmd.ExecuteReader();
        int cantidad = Math.Min(LimiteColumnas, lector.FieldCount);
        for (int c = 0; c < cantidad; c++) columnas.Add(lector.GetName(c));
        while (lector.Read())
        {
            var fila = new string?[cantidad];
            for (int c = 0; c < cantidad; c++) fila[c] = Texto(lector.GetValue(c));
            filas.Add(fila);
        }
        return JsonSerializer.Serialize(new { nombre, columnas, filas, total, offset, limite = LimiteFilas });
    }

    private static List<Tabla> LeerTablas(string ruta)
    {
        using var conexion = Abrir(ruta);
        using var cmd = conexion.CreateCommand();
        cmd.CommandText = "SELECT name FROM sqlite_master WHERE type IN ('table','view') AND name NOT LIKE 'sqlite_%' ORDER BY name LIMIT 100";
        using var lector = cmd.ExecuteReader();
        var tablas = new List<Tabla>();
        while (lector.Read()) tablas.Add(new Tabla(tablas.Count, lector.GetString(0)));
        return tablas;
    }

    private static SqliteConnection Abrir(string ruta)
    {
        using (var fs = new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        {
            byte[] firma = new byte[16];
            int leido = fs.Read(firma, 0, firma.Length);
            if (leido != 16 || firma[0] != 'S' || firma[1] != 'Q' || firma[2] != 'L' ||
                firma[3] != 'i' || firma[4] != 't' || firma[5] != 'e' || firma[6] != ' ' ||
                firma[7] != 'f' || firma[8] != 'o' || firma[9] != 'r' || firma[10] != 'm' ||
                firma[11] != 'a' || firma[12] != 't' || firma[13] != ' ' || firma[14] != '3')
                throw new InvalidDataException("No es una base SQLite 3 válida");
        }
        var csb = new SqliteConnectionStringBuilder
        {
            DataSource = ruta,
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false
        };
        var conexion = new SqliteConnection(csb.ToString());
        conexion.DefaultTimeout = 5;
        conexion.Open();
        using var soloLectura = conexion.CreateCommand();
        soloLectura.CommandText = "PRAGMA query_only=ON";
        soloLectura.ExecuteNonQuery();
        return conexion;
    }

    private static string Citar(string nombre) => "[" + nombre.Replace("]", "]]") + "]";

    private static string? Texto(object valor)
    {
        if (valor == DBNull.Value) return null;
        if (valor is byte[] bytes)
        {
            string hex = Convert.ToHexString(bytes.Take(64).ToArray());
            return "0x" + hex + (bytes.Length > 64 ? "… (" + bytes.Length + " bytes)" : "");
        }
        string texto = Convert.ToString(valor, CultureInfo.InvariantCulture) ?? "";
        return texto.Length > 2048 ? texto.Substring(0, 2048) + "…" : texto;
    }
}
