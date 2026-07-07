namespace PartnerSalesConsoleReports.Models;

/// <summary>
/// Uma medição de uso: usuários ativos de um serviço em uma data, para um cliente.
/// </summary>
public record UsageRecord(
    string CustomerDomain,
    string CustomerName,
    DateOnly Date,
    string Service,
    long? ActiveUsers,
    long? TotalUsers)
{
    /// <summary>Percentual de usuários ativos sobre o total de usuários do cliente.</summary>
    public double? ActivePercentage =>
        ActiveUsers.HasValue && TotalUsers is > 0
            ? Math.Round(100.0 * ActiveUsers.Value / TotalUsers.Value, 2)
            : null;
}
