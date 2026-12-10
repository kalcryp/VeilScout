using StatisticsAnalysisTool.Models.NetworkModel;
using System.Collections.Generic;
using System.Threading;

namespace StatisticsAnalysisTool.Network.Manager;

/// <summary>
/// Estado del loot descubierto (items que el servidor anuncia con un ObjectId y
/// que despues aparecen en un slot de contenedor).
///
/// Antes vivia en una List&lt;DiscoveredItem&gt; dentro de LootController con dos
/// problemas:
///   - AddDiscoveredItem DESCARTABA el item nuevo si el ObjectId ya existia.
///     Como el servidor recicla los ObjectId, el item nuevo nunca se registraba
///     y el pickup se perdia en silencio.
///   - La lista no se depuraba hasta cambiar de cluster.
///
/// Ahora: el item nuevo REEMPLAZA al viejo con el mismo ObjectId, y las entradas
/// mas viejas se expulsan por capacidad.
/// </summary>
public sealed class DiscoveredLootStore
{
    private readonly int _capacity;
    private readonly Dictionary<long, DiscoveredItem> _byObjectId = [];
    private readonly Queue<long> _insertionOrder = new();

    // El store se consulta desde los hilos de captura de red.
    private readonly Lock _sync = new();

    public DiscoveredLootStore(int capacity = 512)
    {
        _capacity = capacity > 0 ? capacity : 1;
    }

    public int Count
    {
        get
        {
            lock (_sync)
            {
                return _byObjectId.Count;
            }
        }
    }

    /// <summary>
    /// Agrega el item. Devuelve true si el ObjectId era nuevo, false si se
    /// reemplazo una entrada previa con el mismo ObjectId.
    /// </summary>
    public bool TryAdd(DiscoveredItem item)
    {
        if (item is null)
        {
            return false;
        }

        lock (_sync)
        {
            var isNew = !_byObjectId.ContainsKey(item.ObjectId);

            if (!isNew)
            {
                _byObjectId[item.ObjectId] = item;
                return false;
            }

            _byObjectId[item.ObjectId] = item;
            _insertionOrder.Enqueue(item.ObjectId);

            while (_insertionOrder.Count > _capacity)
            {
                var oldest = _insertionOrder.Dequeue();
                _byObjectId.Remove(oldest);
            }

            return true;
        }
    }

    public DiscoveredItem Find(long objectId)
    {
        lock (_sync)
        {
            return _byObjectId.GetValueOrDefault(objectId);
        }
    }

    public void Clear()
    {
        lock (_sync)
        {
            _byObjectId.Clear();
            _insertionOrder.Clear();
        }
    }
}
