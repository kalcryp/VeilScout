using FluentAssertions;
using NUnit.Framework;
using StatisticsAnalysisTool.Common;
using StatisticsAnalysisTool.Models;
using StatisticsAnalysisTool.Models.NetworkModel;
using StatisticsAnalysisTool.Network.Manager;
using StatisticsAnalysisTool.Network.PacketProviders;
using System;
using System.Collections.Generic;
using System.Linq;

namespace StatisticsAnalysisTool.UnitTests.Network.Manager;

[TestFixture]
public class LootRegistryScenarioTests
{
    private static readonly DateTime T0 = new(2026, 5, 20, 12, 0, 0, DateTimeKind.Utc);

    private static Loot Mk(int itemIndex, int quantity, string lootedFrom, string lootedBy, DateTime utc)
    {
        return new Loot
        {
            ItemIndex = itemIndex,
            Quantity = quantity,
            LootedFromName = lootedFrom,
            LootedByName = lootedBy,
            UtcPickupTime = utc
        };
    }

    /// <summary>
    /// Simula el pipeline de registro: clasificacion de basura + deduplicacion.
    /// Devuelve las entradas que llegaron efectivamente al registro.
    /// </summary>
    private static List<Loot> RunRegistry(IEnumerable<Loot> candidates, LootDeduplicationWindow window)
    {
        var recorded = new List<Loot>();

        foreach (var candidate in candidates)
        {
            if (candidate.IsSilver || ItemTrashClassifier.IsTrashByIndex(candidate.ItemIndex))
            {
                continue;
            }

            if (window.IsDuplicate(candidate))
            {
                continue;
            }

            window.Record(candidate);
            recorded.Add(candidate);
        }

        return recorded;
    }

    [Test]
    public void Escenario1_DosJugadoresMismoItemEn1s_RegistraLasDosEntradas()
    {
        var window = new LootDeduplicationWindow();

        var recorded = RunRegistry(
        [
            Mk(1841, 1, "Direboar@MOB", "PlayerOne", T0),
            Mk(1841, 1, "Direboar@MOB", "PlayerTwo", T0.AddSeconds(1))
        ], window);

        recorded.Should().HaveCount(2);
        recorded.Select(x => x.LootedByName).Should().BeEquivalentTo(["PlayerOne", "PlayerTwo"]);
    }

    [Test]
    public void Escenario2_DuplicadoRealDelMismoJugador_RegistraUnaSolaEntrada()
    {
        var window = new LootDeduplicationWindow();

        var recorded = RunRegistry(
        [
            Mk(1841, 1, "Direboar@MOB", "PlayerOne", T0),
            Mk(1841, 1, "Direboar@MOB", "PlayerOne", T0.AddMilliseconds(400))
        ], window);

        recorded.Should().HaveCount(1);
    }

    [Test]
    public void Escenario3_ItemDesconocido_NoSeDescartaComoBasura()
    {
        ItemTrashClassifier.IsTrashByIndex(int.MaxValue)
            .Should().BeFalse("un indice desconocido no es basura: el loot se conserva");
        ItemTrashClassifier.IsTrash(new Item { Index = 512, UniqueName = "T5_TRASH" })
            .Should().BeTrue();
    }

    [Test]
    public void Escenario4_CambioDeCluster_LimpiaElLootDescubierto()
    {
        var store = new DiscoveredLootStore();
        store.TryAdd(new DiscoveredItem { ObjectId = 437, ItemIndex = 1521, Quantity = 1 });
        store.Find(437).Should().NotBeNull();

        store.Clear();

        store.Find(437).Should().BeNull("al cambiar de cluster el loot descubierto se limpia");
        store.Count.Should().Be(0);
    }

    [Test]
    public void Escenario5_FragmentosIP_ReensamblanElDatagramaCompleto()
    {
        var reassembler = new Ipv4FragmentReassembler();

        reassembler.AddFragment("10.0.0.1", "10.0.0.2", 1234, 17, 0, true, new byte[] { 1, 2, 3, 4 })
            .Should().BeNull("falta el segundo fragmento");

        var result = reassembler.AddFragment("10.0.0.1", "10.0.0.2", 1234, 17, 4, false, new byte[] { 5, 6 });

        result.Should().NotBeNull();
        result.Should().Equal(1, 2, 3, 4, 5, 6);
    }
}
