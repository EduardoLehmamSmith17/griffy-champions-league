using System.Globalization;
using System.Text;
using Griffy.Domain.Catalog;

namespace Griffy.Application.Catalog;

/// <summary>
/// Club catalog CSV (DP-19: filled by the organizer, no scraping).
/// Header (Portuguese, any order). Required: nome;estrelas. Optional: nome_curto;pais;liga;tipo and, for older
/// files, cor_principal;cor_secundaria;ataque;meio;defesa;geral. Without a color, one is derived from the name.
/// Delimiter ';' or ','; stars accept "4,5" or "4.5".
/// </summary>
public static class ClubCsv
{
    public const int MaxRows = 2000;
    public const int MaxBytes = 1024 * 1024;

    public static readonly string[] Columns =
        ["nome", "nome_curto", "pais", "liga", "tipo", "cor_principal", "cor_secundaria", "estrelas", "ataque", "meio", "defesa", "geral"];

    private static readonly string[] RequiredColumns = ["nome", "estrelas"];

    private static readonly string[] MonogramPalette =
        ["#1E3A8A", "#7F1D1D", "#065F46", "#4C1D95", "#9A3412", "#0F766E", "#334155", "#854D0E"];

    public static string Template =>
        "nome;nome_curto;pais;liga;tipo;estrelas\n"
        + "Exemplo FC;EXF;Brasil;Liga Exemplo;clube;4,5\n";

    /// <summary>Stable color per club name, used by the crest monogram (same palette as the admin form).</summary>
    public static string MonogramColor(string name)
    {
        uint hash = 0;
        foreach (var c in name)
        {
            hash = unchecked((hash * 31) + c);
        }

        return MonogramPalette[hash % (uint)MonogramPalette.Length];
    }

    public static ClubCsvParseResult Parse(string text)
    {
        var errors = new List<string>();
        var rows = new List<ClubCsvRow>();
        var lines = SplitRecords(text.TrimStart('﻿'));
        if (lines.Count == 0)
        {
            return new ClubCsvParseResult(rows, ["Arquivo vazio."]);
        }

        var delimiter = lines[0].Contains(';', StringComparison.Ordinal) ? ';' : ',';
        var header = ParseFields(lines[0], delimiter).Select(h => h.Trim().ToLowerInvariant()).ToList();
        foreach (var required in RequiredColumns.Where(r => !header.Contains(r)))
        {
            errors.Add($"Coluna obrigatória ausente: {required}.");
        }

        foreach (var unknown in header.Where(h => !Columns.Contains(h)))
        {
            errors.Add($"Coluna desconhecida: {unknown}.");
        }

        if (errors.Count > 0)
        {
            return new ClubCsvParseResult(rows, errors);
        }

        if (lines.Count - 1 > MaxRows)
        {
            return new ClubCsvParseResult(rows, [$"Máximo de {MaxRows} linhas por importação."]);
        }

        for (var i = 1; i < lines.Count; i++)
        {
            if (string.IsNullOrWhiteSpace(lines[i]))
            {
                continue;
            }

            var fields = ParseFields(lines[i], delimiter);
            string Get(string column)
            {
                var index = header.IndexOf(column);
                return index >= 0 && index < fields.Count ? fields[index].Trim() : string.Empty;
            }

            var rowErrors = new List<string>();
            if (fields.Count != header.Count)
            {
                rowErrors.Add($"Esperadas {header.Count} colunas, encontradas {fields.Count}.");
            }

            var type = ParseType(Get("tipo"), rowErrors);
            var stars = ParseStars(Get("estrelas"), rowErrors);
            var row = new ClubCsvRow(
                Line: i + 1,
                Name: Get("nome"),
                ShortName: NullIfEmpty(Get("nome_curto")),
                Country: NullIfEmpty(Get("pais")),
                League: NullIfEmpty(Get("liga")),
                Type: type,
                PrimaryColor: Get("cor_principal") is { Length: > 0 } color ? color : MonogramColor(Get("nome")),
                SecondaryColor: NullIfEmpty(Get("cor_secundaria")),
                StarsTenths: stars,
                Attack: ParseRating(Get("ataque"), "ataque", rowErrors),
                Midfield: ParseRating(Get("meio"), "meio", rowErrors),
                Defence: ParseRating(Get("defesa"), "defesa", rowErrors),
                Overall: ParseRating(Get("geral"), "geral", rowErrors),
                Errors: rowErrors);
            rows.Add(row);
        }

        return new ClubCsvParseResult(rows, errors);
    }

    private static string? NullIfEmpty(string value) => value.Length == 0 ? null : value;

    private static ClubType ParseType(string value, List<string> errors)
    {
        switch (value.Trim().ToLowerInvariant())
        {
            case "":
            case "clube":
                return ClubType.Club;
            case "selecao":
            case "seleção":
                return ClubType.NationalTeam;
            case "especial":
                return ClubType.Special;
            default:
                errors.Add($"Tipo inválido: \"{value}\" (use clube, selecao ou especial).");
                return ClubType.Club;
        }
    }

    private static int ParseStars(string value, List<string> errors)
    {
        if (decimal.TryParse(value.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var stars))
        {
            var tenths = stars * 10;
            if (tenths == decimal.Truncate(tenths) && ClubEdition.IsValidStars((int)tenths))
            {
                return (int)tenths;
            }
        }

        errors.Add($"Estrelas inválidas: \"{value}\" (use de 0,5 a 5 em passos de 0,5).");
        return 0;
    }

    private static int? ParseRating(string value, string column, List<string> errors)
    {
        if (value.Length == 0)
        {
            return null;
        }

        if (int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var rating) && rating is >= 1 and <= 99)
        {
            return rating;
        }

        errors.Add($"Valor inválido em {column}: \"{value}\" (1 a 99).");
        return null;
    }

    /// <summary>Splits records honouring quoted fields that contain line breaks.</summary>
    private static List<string> SplitRecords(string text)
    {
        var records = new List<string>();
        var current = new StringBuilder();
        var inQuotes = false;
        foreach (var c in text)
        {
            if (c == '"')
            {
                inQuotes = !inQuotes;
            }

            if (c == '\r' && !inQuotes)
            {
                continue;
            }

            if (c == '\n' && !inQuotes)
            {
                // Every physical line is kept (even blank ones) so reported line numbers match the file.
                records.Add(current.ToString());
                current.Clear();
                continue;
            }

            current.Append(c);
        }

        if (current.Length > 0)
        {
            records.Add(current.ToString());
        }

        return records.Count == 1 && records[0].Length == 0 ? [] : records;
    }

    private static List<string> ParseFields(string line, char delimiter)
    {
        var fields = new List<string>();
        var current = new StringBuilder();
        var inQuotes = false;
        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (inQuotes)
            {
                if (c == '"' && i + 1 < line.Length && line[i + 1] == '"')
                {
                    current.Append('"');
                    i++;
                }
                else if (c == '"')
                {
                    inQuotes = false;
                }
                else
                {
                    current.Append(c);
                }
            }
            else if (c == '"')
            {
                inQuotes = true;
            }
            else if (c == delimiter)
            {
                fields.Add(current.ToString());
                current.Clear();
            }
            else
            {
                current.Append(c);
            }
        }

        fields.Add(current.ToString());
        return fields;
    }
}

public sealed record ClubCsvRow(
    int Line,
    string Name,
    string? ShortName,
    string? Country,
    string? League,
    ClubType Type,
    string PrimaryColor,
    string? SecondaryColor,
    int StarsTenths,
    int? Attack,
    int? Midfield,
    int? Defence,
    int? Overall,
    List<string> Errors);

public sealed record ClubCsvParseResult(IReadOnlyList<ClubCsvRow> Rows, IReadOnlyList<string> FileErrors);
