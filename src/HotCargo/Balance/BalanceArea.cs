using HotCargo.Core;

namespace HotCargo.Balance;

/// <summary>Entry point of the Balance area: the economy patches (BALANCE.md).</summary>
public static class BalanceArea
{
    public static void Register()
    {
        TunablesFile.Validators.Add((t, require) =>
        {
            var b = t.Balance;
            require(b.StationFuelPerMillion >= 0 && b.StationFuelMinimum >= 0, "Balance.StationFuelPerMillion and StationFuelMinimum must not be negative");
            require(b.FuelPrice >= 1 && b.FuelStackSize >= 1, "Balance.FuelPrice and FuelStackSize must be 1 or more");
            require(b.BuildStackSize >= 1, "Balance.BuildStackSize must be 1 or more");
            require(b.BuildStackResources.All(r => !string.IsNullOrWhiteSpace(r)), "Balance.BuildStackResources must not hold an empty name");
            require(b.MapJumpFuelCostPerMassDistance >= 0 && b.LocalJumpFuelCostPerMassDistance >= 0, "Balance jump fuel costs must not be negative");
            require(b.StationFuelTypedMin is >= 0 and <= 1 && b.StationFuelTypedMax >= b.StationFuelTypedMin && b.StationFuelTypedMax <= 1
                && b.StationFuelUntypedMin is >= 0 and <= 1 && b.StationFuelUntypedMax >= b.StationFuelUntypedMin && b.StationFuelUntypedMax <= 1,
                "Balance.StationFuel shares must be 0 to 1, min at most max");
        });
        FuelRules.Register();
        Run.Hooks.NewRunStarted += StationFuelFloor.OnNewRun;
        Run.Hooks.SystemEntered += StationFuelFloor.OnSystemEntered;
        // A new fuel floor tops up the live stations at once (TUNABLES.md). A lower floor takes no fuel away.
        Run.Hooks.TunablesApplied += StationFuelFloor.OnTunablesApplied;
        BalanceAutotest.Register();
    }
}
