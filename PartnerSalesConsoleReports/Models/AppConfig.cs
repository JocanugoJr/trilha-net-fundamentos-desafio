using System.Text.Json;
using System.Text.Json.Serialization;

namespace PartnerSalesConsoleReports.Models;

/// <summary>
/// Configuração do aplicativo, carregada de appsettings.json.
/// </summary>
public class AppConfig
{
    /// <summary>Caminho do arquivo de chave JSON da conta de serviço (service account).</summary>
    public string ServiceAccountKeyFile { get; set; } = "service-account.json";

    /// <summary>Dados do revendedor (Partner Sales Console).</summary>
    public ResellerConfig Reseller { get; set; } = new();

    /// <summary>
    /// Se verdadeiro, descobre os clientes automaticamente via Cloud Channel API
    /// (lista de clientes do Partner Sales Console).
    /// </summary>
    public bool DiscoverCustomersFromChannel { get; set; } = true;

    /// <summary>
    /// Clientes configurados manualmente. Para clientes descobertos via Channel API,
    /// esta lista serve como mapeamento domínio -> e-mail do administrador a impersonar.
    /// </summary>
    public List<CustomerConfig> Customers { get; set; } = new();

    /// <summary>
    /// Serviços do Google Workspace a medir. O nome deve corresponder à categoria de
    /// parâmetro da Reports API (gmail, drive, meet, chat, calendar, docs, sheets...).
    /// </summary>
    public List<string> Services { get; set; } = new() { "gmail", "drive", "meet", "chat" };

    /// <summary>Janela de atividade em dias usada nos parâmetros num_{N}day_active_users (1, 7 ou 30).</summary>
    public int ActiveUserWindowDays { get; set; } = 7;

    public static AppConfig Load(string path)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException(
                $"Arquivo de configuração não encontrado: {path}. " +
                "Copie appsettings.example.json para appsettings.json e preencha os valores.");

        var options = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        };
        return JsonSerializer.Deserialize<AppConfig>(File.ReadAllText(path), options)
               ?? throw new InvalidOperationException($"Configuração inválida em {path}.");
    }
}

public class ResellerConfig
{
    /// <summary>E-mail de um administrador do domínio do revendedor (impersonado para a Cloud Channel API).</summary>
    public string AdminEmail { get; set; } = "";

    /// <summary>ID da conta Cloud Channel do revendedor (ex.: "C012abc34"). Usado como accounts/{AccountId}.</summary>
    public string AccountId { get; set; } = "";
}

public class CustomerConfig
{
    /// <summary>Domínio principal do cliente (ex.: cliente.com.br).</summary>
    public string Domain { get; set; } = "";

    /// <summary>
    /// E-mail de um administrador do cliente a ser impersonado na Reports API.
    /// Requer delegação em todo o domínio autorizada no Admin Console do cliente.
    /// </summary>
    public string AdminEmail { get; set; } = "";

    /// <summary>Nome de exibição (preenchido automaticamente quando descoberto via Channel API).</summary>
    [JsonIgnore]
    public string? DisplayName { get; set; }
}
