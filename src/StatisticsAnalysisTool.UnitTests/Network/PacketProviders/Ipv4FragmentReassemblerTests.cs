using FluentAssertions;
using NUnit.Framework;
using StatisticsAnalysisTool.Network.PacketProviders;
using System;
using System.Threading;

namespace StatisticsAnalysisTool.UnitTests.Network.PacketProviders;

[TestFixture]
public class Ipv4FragmentReassemblerTests
{
    [Test]
    public void AddFragment_Incomplete_ReturnsNull()
    {
        var reassembler = new Ipv4FragmentReassembler();

        var result = reassembler.AddFragment("10.0.0.1", "10.0.0.2", 1234, 17, 0, true, new byte[] { 1, 2, 3, 4 });

        result.Should().BeNull();
        reassembler.PendingCount.Should().Be(1);
    }

    [Test]
    public void AddFragment_AllFragments_ReturnsReassembledPayload()
    {
        var reassembler = new Ipv4FragmentReassembler();

        reassembler.AddFragment("10.0.0.1", "10.0.0.2", 1234, 17, 0, true, new byte[] { 1, 2, 3, 4 });
        var result = reassembler.AddFragment("10.0.0.1", "10.0.0.2", 1234, 17, 4, false, new byte[] { 5, 6 });

        result.Should().NotBeNull();
        result.Should().Equal(1, 2, 3, 4, 5, 6);
        reassembler.PendingCount.Should().Be(0);
    }

    [Test]
    public void AddFragment_OutOfOrderFragments_ReturnsReassembledPayload()
    {
        var reassembler = new Ipv4FragmentReassembler();

        var result = reassembler.AddFragment("10.0.0.1", "10.0.0.2", 1234, 17, 4, false, new byte[] { 5, 6 });
        result.Should().BeNull("falta el primer fragmento");

        result = reassembler.AddFragment("10.0.0.1", "10.0.0.2", 1234, 17, 0, true, new byte[] { 1, 2, 3, 4 });
        result.Should().NotBeNull();
        result.Should().Equal(1, 2, 3, 4, 5, 6);
    }

    [Test]
    public void AddFragment_DifferentIdentification_IsADifferentDatagram()
    {
        var reassembler = new Ipv4FragmentReassembler();

        reassembler.AddFragment("10.0.0.1", "10.0.0.2", 1234, 17, 0, true, new byte[] { 1, 2, 3, 4 });
        var result = reassembler.AddFragment("10.0.0.1", "10.0.0.2", 5678, 17, 4, false, new byte[] { 5, 6 });

        result.Should().BeNull("son datagramas distintos");
    }

    [Test]
    public void AddFragment_ExpiredFragment_IsDropped()
    {
        var reassembler = new Ipv4FragmentReassembler(timeout: TimeSpan.FromMilliseconds(1));

        reassembler.AddFragment("10.0.0.1", "10.0.0.2", 1234, 17, 0, true, new byte[] { 1, 2, 3, 4 });
        Thread.Sleep(20);
        var result = reassembler.AddFragment("10.0.0.1", "10.0.0.2", 1234, 17, 4, false, new byte[] { 5, 6 });

        result.Should().BeNull();
    }
}
