using VeilScout.Enumerations;

namespace VeilScout.Dungeon.Models;

public class CheckPointDto
{
    public int Id { get; set; }
    public CheckPointStatus Status { get; set; }
}