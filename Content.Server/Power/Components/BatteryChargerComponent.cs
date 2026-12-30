using Content.Server.Power.NodeGroups;
using Content.Shared.Power.Components;

namespace Content.Server.Power.Components
{
    /// <summary>
    ///     Connects the loading side of a <see cref="BatteryComponent"/> to a non-APC power network.
    /// </summary>
    [RegisterComponent]
    public sealed partial class BatteryChargerComponent : BasePowerNetComponent
    {
        protected override void AddSelfToNet(IPowerNet net) =>
#pragma warning disable CS0618 // Starlight, BaseNetConnectorComponent callbacks do not yet provide the owner UID.
            net.AddCharger((Owner, this));
#pragma warning restore CS0618

        protected override void RemoveSelfFromNet(IPowerNet net) =>
#pragma warning disable CS0618 // Starlight, BaseNetConnectorComponent callbacks do not yet provide the owner UID.
            net.RemoveCharger((Owner, this));
#pragma warning restore CS0618

    }
}
