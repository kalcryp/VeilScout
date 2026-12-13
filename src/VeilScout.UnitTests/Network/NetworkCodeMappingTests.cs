using FluentAssertions;
using NUnit.Framework;
using VeilScout.Network;

namespace VeilScout.UnitTests.Network;

/// <summary>
/// Los codigos de red de Albion son posicionales: agregar, quitar o reordenar
/// una entrada del enum mueve TODOS los codigos siguientes y los handlers dejan
/// de recibir eventos sin ningun error visible ("el loot logger solo registra lo
/// mio"). Estos tests fijan los codigos de los eventos que mas nos importan para
/// que un cambio accidental en el enum falle en CI en lugar de en el juego.
///
/// Referencia: Albion 10.0.4 (StatisticsAnalysisTool 1540c458, publicado en v10.1.0).
/// </summary>
[TestFixture]
public class NetworkCodeMappingTests
{
    [TestCase(EventCodes.OtherGrabbedLoot, 278)]
    [TestCase(EventCodes.InCombatStateUpdate, 277)]
    [TestCase(EventCodes.Died, 164)]
    [TestCase(EventCodes.NewLoot, 98)]
    [TestCase(EventCodes.NewMob, 123)]
    [TestCase(EventCodes.UpdateFame, 82)]
    [TestCase(EventCodes.TreasureChestUsingStart, 279)]
    [TestCase(EventCodes.PartyJoined, 230)]
    [TestCase(EventCodes.PartyDisbanded, 231)]
    [TestCase(EventCodes.PartyPlayerJoined, 232)]
    [TestCase(EventCodes.PartyChangedOrder, 233)]
    [TestCase(EventCodes.PartyPlayerLeft, 234)]
    public void EventCodes_MatchGame10_0_4(EventCodes eventCode, int expectedWireCode)
    {
        ((int) eventCode).Should().Be(expectedWireCode);
    }

    [TestCase(OperationCodes.AuctionGetLoadoutOffers, 458)]
    [TestCase(OperationCodes.AuctionBuyLoadoutOffer, 459)]
    public void OperationCodes_MatchGame10_0_4(OperationCodes operationCode, int expectedWireCode)
    {
        ((int) operationCode).Should().Be(expectedWireCode);
    }
}
