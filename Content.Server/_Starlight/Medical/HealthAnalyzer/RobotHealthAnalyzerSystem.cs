using Content.Shared._FarHorizons.Silicons.IPC.Components;
using Content.Shared._Starlight.Medical.HealthAnalyzer;
using Content.Shared._Starlight.Silicons.Borgs;
using Content.Shared.Damage.Systems;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Power.EntitySystems;
using Content.Shared.PowerCell;
using Content.Shared.PowerCell.Components;
using Content.Shared.Silicons.Borgs.Components;

namespace Content.Server._Starlight.Medical.HealthAnalyzer;

/// <summary>
/// Adds robot specific states (battery, lock down, reboot) to the analyzer UI state for borgs and IPCs.
/// </summary>
public sealed partial class RobotHealthAnalyzerSystem : EntitySystem
{
    [Dependency] private SharedBatterySystem _battery = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private MobThresholdSystem _mobThreshold = default!;
    [Dependency] private PowerCellSystem _powerCell = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<PowerCellSlotComponent, CollectHealthAnalyzerExtensionsEvent>(OnCollect);
    }

    private void OnCollect(Entity<PowerCellSlotComponent> robot, ref CollectHealthAnalyzerExtensionsEvent args)
    {
        var isBorg = HasComp<BorgChassisComponent>(robot);
        TryComp<IPCReviveComponent>(robot, out var revive);

        if (!isBorg && revive == null)
            return;

        if (_powerCell.TryGetBatteryFromSlot(robot.AsNullable(), out var battery))
        {
            var chargeLevel = Math.Clamp(_battery.GetChargeLevel(battery.Value.AsNullable()), 0f, 1f);

            args.Vitals.Add(new HealthAnalyzerVitalsBlockData
            {
                Name = Loc.GetString("starlight-health-analyzer-window-entity-battery-text"),
                Value = $"{chargeLevel * 100:F0} %",

                HasBar = true,
                BarRatio = chargeLevel,

                ValueColor = chargeLevel <= 0f ? Color.Red : Color.White,
                BarColor = HealthAnalyzerFormatting.GetDamageSeverityColorUi(1f - chargeLevel),
            });

            if (chargeLevel <= 0f)
                Add(args.Abnormalities, "starlight-health-analyzer-abnormality-out-of-power", "#F74D4A");
        }
        else
        {
            Add(args.Abnormalities, "starlight-health-analyzer-abnormality-no-power-cell", "#F74D4A");
        }

        if (HasComp<BorgLockdownComponent>(robot))
            Add(args.Abnormalities, "starlight-health-analyzer-abnormality-system-locked", "#F79B4A");

        // Same conditions the reboot verb checks: dead, but repaired enough to come back.
        if (revive is { RebootButton: true }
            && _mobState.IsDead(robot)
            && _mobThreshold.TryGetThresholdForState(robot, MobState.Dead, out var deadThreshold)
            && _damageable.GetTotalDamage(robot.Owner) <= deadThreshold)
        {
            Add(args.Abnormalities, "starlight-health-analyzer-abnormality-requires-reboot", "#F7CE4A");
        }
    }

    private void Add(List<HealthAnalyzerAbnormalityData> abnormalities, string description, string color) =>
        abnormalities.Add(new HealthAnalyzerAbnormalityData
        {
            Description = Loc.GetString(description),
            Color = Color.FromHex(color),
        });
}
