using System.Text;

namespace Griffy.Application.Common;

/// <summary>Small RFC 4180-style CSV reader shared by every import (clubs, historical titles). Accepts ; or , as delimiter.</summary>
public static class Csv
{
    /// <summary>Splits records honouring quoted fields that contain line breaks.</summary>
    public static List<string> SplitRecords(string text)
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

    public static List<string> ParseFields(string line, char delimiter)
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
