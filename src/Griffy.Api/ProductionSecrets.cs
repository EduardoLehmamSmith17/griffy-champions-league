namespace Griffy.Api;

internal static class ProductionSecrets
{
    /// <summary>
    /// User-secrets store for the Production environment (Neon connection string, R2 keys, local token).
    /// Set values with: dotnet user-secrets set KEY VALUE --id griffy-champions-league-api-production
    /// </summary>
    public const string UserSecretsId = "griffy-champions-league-api-production";
}
