using VeilScout.Models.NetworkModel;
using System.Threading.Tasks;

namespace VeilScout.Network.Manager;

public interface ILootController
{
    public Task AddLootedItemAsync(Loot loot);
    public Task AddLootAsync(Loot loot);
}