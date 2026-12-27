namespace SC2AICommander.Api.Tests;

[TestClass]
[DoNotParallelize]
public class Sc2PortTests
{
    [TestMethod]
    public void ReservationSkipsReservedAndExcludedPorts()
    {
        var candidates = new Queue<int>([6119, 40000, 40000, 40001]);

        var first = Sc2PortReservations.Reserve(candidates.Dequeue);
        var second = Sc2PortReservations.Reserve(candidates.Dequeue);
        Sc2PortReservations.Release(first);
        Sc2PortReservations.Release(second);

        Assert.AreEqual(40000, first);
        Assert.AreEqual(40001, second);
    }

    [TestMethod]
    public void DefaultCandidatesAreFreeAndDistinct()
    {
        var ports = new List<int>();
        try
        {
            for (var i = 0; i < 50; i++)
            {
                var port = Sc2PortReservations.Reserve(Sc2PortReservations.NextFreeCandidate);
                ports.Add(port);
                Assert.IsFalse(NativeMethods.ReadTcpListeners().Any(row => row.Port == port), $"port {port}");
            }

            Assert.HasCount(50, ports.Distinct().ToList());
            Assert.DoesNotContain(6119, ports);
        }
        finally
        {
            ports.ForEach(Sc2PortReservations.Release);
        }
    }
}
