using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Yasin.AudioSystem2.Editor
{
    internal static class Csv
    {
        public static string Escape(string cell) =>
            cell.IndexOfAny(new[] { ',', ';', '\t', '"', '\n', '\r' }) < 0 ? cell : $"\"{cell.Replace("\"", "\"\"")}\"";

        /// <summary>Splits CSV into records with the line each one starts on. Quoted cells may contain line breaks.</summary>
        public static List<(int line, List<string> cells)> Parse(string csv)
        {
            csv = csv.TrimStart('\uFEFF');
            int headerEnd = csv.IndexOfAny(new[] { '\r', '\n' });
            string header = headerEnd < 0 ? csv : csv.Substring(0, headerEnd);
            char separator = new[] { ',', ';', '\t' }.OrderByDescending(candidate => header.Count(c => c == candidate)).First();

            var records = new List<(int, List<string>)>();
            var cells = new List<string>();
            var cell = new StringBuilder();
            bool quoted = false;
            int line = 1;
            int startLine = 1;

            void EndRecord()
            {
                cells.Add(cell.ToString());
                cell.Clear();
                if (cells.Any(value => value.Trim().Length > 0))
                    records.Add((startLine, cells));
                cells = new List<string>();
            }

            for (int i = 0; i < csv.Length; i++)
            {
                char current = csv[i];
                if (current == '\n')
                    line++;

                if (quoted)
                {
                    if (current != '"')
                        cell.Append(current);
                    else if (i + 1 < csv.Length && csv[i + 1] == '"')
                        cell.Append(csv[i++]);
                    else
                        quoted = false;
                }
                else if (current == '"' && cell.Length == 0)
                {
                    quoted = true;
                }
                else if (current == separator)
                {
                    cells.Add(cell.ToString());
                    cell.Clear();
                }
                else if (current == '\n')
                {
                    EndRecord();
                    startLine = line;
                }
                else if (current != '\r')
                {
                    cell.Append(current);
                }
            }

            if (quoted)
                throw new ArgumentException($"Line {startLine}: a quoted cell is not closed.");
            EndRecord();
            return records;
        }
    }
}
