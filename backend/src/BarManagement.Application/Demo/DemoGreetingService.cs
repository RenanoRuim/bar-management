namespace BarManagement.Application.Demo;

public sealed class DemoGreetingService : IDemoGreetingService
{
    public DemoGreetingResponse GetGreeting()
    {
        return new DemoGreetingResponse("A API está pronta para começar.");
    }
}
