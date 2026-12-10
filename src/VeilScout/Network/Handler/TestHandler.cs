using System.Threading.Tasks;
using VeilScout.Network.Events;

namespace VeilScout.Network.Handler;

public class TestHandler
{
    public TestHandler()
    {
    }

    public async Task OnActionAsync(TestEvent testEvent)
    {
        await Task.CompletedTask;
    }
}