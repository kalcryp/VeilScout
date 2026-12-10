namespace StatisticsAnalysisTool.Enumerations;

public enum LootTimestampSource
{
    /// <summary>La hora viene de DateTime.UtcNow en el momento del parseo.</summary>
    ParseTime = 0,

    /// <summary>La hora viene del timestamp del servidor que trae el evento.</summary>
    ServerEvent = 1
}
