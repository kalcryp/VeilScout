using System.Threading.Tasks;
using VeilScout.Enumerations;
using VeilScout.Network.Events;

namespace VeilScout.Network.Handler;

public class TestHandler3
{
    public TestHandler3()
    {
    }

    public async Task OnActionAsync(TestEvent3 value)
    {
        await Task.CompletedTask;
    }
}