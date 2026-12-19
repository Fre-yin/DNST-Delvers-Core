namespace DungeonSettlersDelvers.Core;

internal static class CampaignGuidRules
{
    internal const string ApiVersion = "1.9.0";

    internal static string Text(Guid campaign) => campaign == Guid.Empty ? null : campaign.ToString("D");
}