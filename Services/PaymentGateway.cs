using EngineeringHub.Models;

namespace EngineeringHub.Services;

public record GatewayResult(bool Success, string Reference);

// The rest of the app only talks to this interface. To use a real provider later,
// write a new class that implements it and change ONE line in Program.cs.
public interface IPaymentGateway
{
    Task<GatewayResult> ChargeAsync(decimal amount, PaymentMethod method, string idempotencyKey);
}

// First-version simulation: no real money, no card numbers, nothing sensitive is stored.
public class SimulatedPaymentGateway : IPaymentGateway
{
    public Task<GatewayResult> ChargeAsync(decimal amount, PaymentMethod method, string idempotencyKey)
    {
        // The reference is generated on the SERVER, never taken from the browser.
        var reference = "SIM-" + Guid.NewGuid().ToString("N")[..16].ToUpper();
        return Task.FromResult(new GatewayResult(amount > 0, reference));
    }
}
