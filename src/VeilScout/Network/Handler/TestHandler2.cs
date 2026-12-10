using System.Threading.Tasks;
using VeilScout.Network.Events;

namespace VeilScout.Network.Handler;

public class TestHandler2
{
    public TestHandler2()
    {
    }

    public async Task OnActionAsync(TestEvent2 value)
    {
        await Task.CompletedTask;
    }
}