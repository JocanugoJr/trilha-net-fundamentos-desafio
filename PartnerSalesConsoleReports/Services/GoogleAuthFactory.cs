using Google.Apis.Auth.OAuth2;

namespace PartnerSalesConsoleReports.Services;

/// <summary>
/// Cria credenciais de conta de serviço com delegação em todo o domínio
/// (domain-wide delegation), impersonando um usuário administrador.
/// </summary>
public static class GoogleAuthFactory
{
    public const string ReportsReadonlyScope = "https://www.googleapis.com/auth/admin.reports.usage.readonly";
    public const string ChannelScope = "https://www.googleapis.com/auth/apps.order";

    public static GoogleCredential CreateDelegated(string keyFilePath, string impersonateEmail, params string[] scopes)
    {
        if (!File.Exists(keyFilePath))
            throw new FileNotFoundException(
                $"Chave da conta de serviço não encontrada: {keyFilePath}. " +
                "Gere uma chave JSON no Google Cloud Console (IAM > Contas de serviço).");

        return CredentialFactory.FromFile<ServiceAccountCredential>(keyFilePath)
            .ToGoogleCredential()
            .CreateScoped(scopes)
            .CreateWithUser(impersonateEmail);
    }
}
