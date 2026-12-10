namespace StatisticsAnalysisTool.Integration;

public static class WbGuildRestriction
{
    public const string AllowedGuildName = "Sea-Sky Fraternity";

    public static bool IsAllowedGuild(string guildName)
    {
        return !string.IsNullOrWhiteSpace(guildName)
               && string.Equals(guildName.Trim(), AllowedGuildName, System.StringComparison.OrdinalIgnoreCase);
    }
}
