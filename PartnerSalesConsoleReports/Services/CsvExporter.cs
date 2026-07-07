using System.Globalization;
using System.Text;
using PartnerSalesConsoleReports.Models;

namespace PartnerSalesConsoleReports.Services;

/// <summary>Exporta os registros de uso para um arquivo CSV.</summary>
public static class CsvExporter
{
    public static void Write(string path, IEnumerable<UsageRecord> records)
    {
        var sb = new StringBuilder();
        sb.AppendLine("cliente,dominio,data,servico,usuarios_ativos,total_usuarios,percentual_ativos");

        foreach (var r in records.OrderBy(r => r.CustomerDomain).ThenBy(r => r.Date).ThenBy(r => r.Service))
        {
            sb.AppendLine(string.Join(",",
                Escape(r.CustomerName),
                Escape(r.CustomerDomain),
                r.Date.ToString("yyyy-MM-dd"),
                Escape(r.Service),
                r.ActiveUsers?.ToString(CultureInfo.InvariantCulture) ?? "",
                r.TotalUsers?.ToString(CultureInfo.InvariantCulture) ?? "",
                r.ActivePercentage?.ToString(CultureInfo.InvariantCulture) ?? ""));
        }

        File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
    }

    private static string Escape(string value) =>
        value.Contains(',') || value.Contains('"')
            ? $"\"{value.Replace("\"", "\"\"")}\""
            : value;
}
