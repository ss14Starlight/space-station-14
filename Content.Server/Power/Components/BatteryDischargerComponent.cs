using Content.Server.Power.NodeGroups;

namespace Content.Server.Power.Components
{
    [RegisterComponent]
    public sealed partial class BatteryDischargerComponent : BasePowerNetComponent
    {
        protected override void AddSelfToNet(IPowerNet net) =>
#pragma warning disable CS0618 // Starlight, BaseNetConnectorComponent callbacks do not yet provide the owner UID.
            net.AddDischarger((Owner, this));
#pragma warning restore CS0618

        protected override void RemoveSelfFromNet(IPowerNet net) =>
#pragma warning disable CS0618 // Starlight, BaseNetConnectorComponent callbacks do not yet provide the owner UID.
            net.RemoveDischarger((Owner, this));
#pragma warning restore CS0618

    }
}
