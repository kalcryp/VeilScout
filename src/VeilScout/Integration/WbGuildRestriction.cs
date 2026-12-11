namespace VeilScout.Integration;

public static class WbGuildRestriction
{
    public const string AllowedGuildName = "True Gentleman";

    public static bool IsAllowedGuild(string guildName)
    {
        return !string.IsNullOrWhiteSpace(guildName)
               && string.Equals(guildName.Trim(), AllowedGuildName, System.StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Solo bloquea cuando el gremio SE CONOCE y no es el permitido. Un gremio
    /// desconocido (null/vacío) no bloquea: el tracking puede haber arrancado con
    /// el personaje ya en juego (o después de reiniciar la app) y en ese caso
    /// nunca llega el JoinResponse que completa LocalUserData.GuildName.
    ///
    /// Antes se usaba IsAllowedGuild en los hooks de loot, así que ese caso
    /// descartaba TODO el loot en silencio (sin log, sin error, sin POST). El
    /// backend igual ancla cada entry al gremio de la API key, así que no
    /// mandarlo no protegía nada: solo perdía datos.
    /// </summary>
    public static bool IsBlockedGuild(string guildName)
    {
        return !string.IsNullOrWhiteSpace(guildName) && !IsAllowedGuild(guildName);
    }
}
