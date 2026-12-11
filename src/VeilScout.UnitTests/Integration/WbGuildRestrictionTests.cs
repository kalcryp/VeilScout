using FluentAssertions;
using NUnit.Framework;
using VeilScout.Integration;

namespace VeilScout.UnitTests.Integration;

[TestFixture]
public class WbGuildRestrictionTests
{
    [Test]
    public void IsAllowedGuild_TrackedGuild_ReturnsTrue()
    {
        WbGuildRestriction.IsAllowedGuild("True Gentleman").Should().BeTrue();
    }

    [Test]
    public void IsAllowedGuild_IsCaseInsensitiveAndTrims()
    {
        WbGuildRestriction.IsAllowedGuild("  true gentleman ").Should().BeTrue();
    }

    [Test]
    public void IsAllowedGuild_OtherGuild_ReturnsFalse()
    {
        WbGuildRestriction.IsAllowedGuild("Sea-Sky Fraternity").Should().BeFalse();
    }

    [Test]
    public void IsAllowedGuild_UnknownGuild_ReturnsFalse()
    {
        WbGuildRestriction.IsAllowedGuild(null).Should().BeFalse();
        WbGuildRestriction.IsAllowedGuild("   ").Should().BeFalse();
    }

    /// <summary>
    /// Un gremio desconocido no puede bloquear: la app arranca con el personaje
    /// ya en juego y nunca llega el JoinResponse que resuelve LocalUserData, así
    /// que bloquear ahí descartaba todo el loot en silencio.
    /// </summary>
    [Test]
    public void IsBlockedGuild_UnknownGuild_DoesNotBlock()
    {
        WbGuildRestriction.IsBlockedGuild(null).Should().BeFalse();
        WbGuildRestriction.IsBlockedGuild(string.Empty).Should().BeFalse();
        WbGuildRestriction.IsBlockedGuild("   ").Should().BeFalse();
    }

    [Test]
    public void IsBlockedGuild_KnownOtherGuild_Blocks()
    {
        WbGuildRestriction.IsBlockedGuild("Sea-Sky Fraternity").Should().BeTrue();
    }

    [Test]
    public void IsBlockedGuild_TrackedGuild_DoesNotBlock()
    {
        WbGuildRestriction.IsBlockedGuild("True Gentleman").Should().BeFalse();
        WbGuildRestriction.IsBlockedGuild(" true gentleman ").Should().BeFalse();
    }
}
