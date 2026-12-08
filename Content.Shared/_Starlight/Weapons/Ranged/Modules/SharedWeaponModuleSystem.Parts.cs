using System.Linq;
using Content.Shared._Starlight.Weapons.Ranged.Components;
using Content.Shared.Verbs;
using Content.Shared.Weapons.Melee.Events;
using Robust.Shared.Containers;
using Robust.Shared.Network;

namespace Content.Shared._Starlight.Weapons.Ranged.Modules;

public abstract partial class SharedWeaponModuleSystem
{
    [Dependency] private INetManager _net = default!;
    [Dependency] private SharedPointLightSystem _light = default!;

    private void InitializeParts()
    {
        SubscribeLocalEvent<WeaponModuleSlotsComponent, EntGotInsertedIntoContainerMessage>(OnWeaponMoved);
        SubscribeLocalEvent<WeaponModuleSlotsComponent, EntGotRemovedFromContainerMessage>(OnWeaponMoved);
    }

    [SubscribeLocalEvent]
    private void OnSlotsMapInit(Entity<WeaponModuleSlotsComponent> ent, ref MapInitEvent _)
    {
        if (_net.IsClient)
            return;

        FillStartingModules(ent);

        if (!TryComp<WeaponModulePresetComponent>(ent, out var preset))
            return;

        foreach (var (path, proto) in preset.Modules.OrderBy(p => p.Key.Count(c => c == '/')))
        {
            var parts = path.Split('/');
            EntityUid? holder = ent.Owner;
            for (var i = 0; i < parts.Length - 1 && holder != null; i++)
            {
                holder = GetSlot(holder.Value, parts[i]) is { } parent ? GetInstalled(holder.Value, parent) : null;
            }

            if (holder == null || GetSlot(holder.Value, parts[^1]) is not { } slot)
            {
                Log.Error($"{ToPrettyString(ent)} has a weapon module preset for missing slot {path}");
                continue;
            }

            if (GetInstalled(holder.Value, slot) is { } existing)
                Del(existing);

            SpawnInContainerOrDrop(proto, holder.Value, GetContainerId(slot));
        }
    }

    [SubscribeLocalEvent]
    private void OnModuleMapInit(Entity<WeaponModuleComponent> ent, ref MapInitEvent _)
    {
        if (_net.IsClient)
            return;

        FillStartingModules(ent);
    }

    private void FillStartingModules(EntityUid holder)
    {
        foreach (var slot in GetSlots(holder))
        {
            if (slot.StartingModule is { } proto && GetInstalled(holder, slot) == null)
                SpawnInContainerOrDrop(proto, holder, GetContainerId(slot));
        }
    }

    private void RefreshParts(Entity<WeaponModuleSlotsComponent> root)
    {
        var comp = root.Comp;
        var hidden = new List<string>();
        var laser = false;
        var light = false;
        var jam = 0f;

        foreach (var entry in GetTree(root))
        {
            WeaponModuleComponent? module = null;
            if (entry.Module is { } uid)
                TryComp(uid, out module);

            if (entry.Depth == 0 && entry.Slot.Layer is { } layer && module is not { UsesBaseLayer: true })
                hidden.Add(layer);

            if (entry.Module == null)
                jam += entry.Slot.EmptyJamChance;

            if (module == null)
                continue;

            laser |= module.Laser;
            light |= module.Light;
        }

        comp.HiddenLayers = hidden;
        comp.HasLaser = laser;
        comp.HasLight = light;
        comp.LaserOn &= laser;
        comp.LightOn &= light;
        ApplyLights(root);

        if (_net.IsServer)
            UpdateJam(root, jam);
    }

    private void UpdateJam(Entity<WeaponModuleSlotsComponent> root, float chance)
    {
        if (chance > 0)
        {
            if (!TryComp<GunJamDefectComponent>(root, out var jam))
            {
                jam = AddComp<GunJamDefectComponent>(root);
                root.Comp.JamFromEmptySlot = true;
            }

            if (root.Comp.JamFromEmptySlot)
                jam.JamChance = chance;
        }
        else if (root.Comp.JamFromEmptySlot)
        {
            RemComp<GunJamDefectComponent>(root);
            root.Comp.JamFromEmptySlot = false;
        }
    }

    private void AddToggleVerbs(Entity<WeaponModuleSlotsComponent> ent, ref GetVerbsEvent<Verb> args)
    {
        if (ent.Comp.HasLaser)
        {
            args.Verbs.Add(new Verb
            {
                Text = Loc.GetString(ent.Comp.LaserOn ? "weapon-module-verb-laser-off" : "weapon-module-verb-laser-on"),
                Act = () => SetLaser(ent, !ent.Comp.LaserOn),
            });
        }

        if (ent.Comp.HasLight)
        {
            args.Verbs.Add(new Verb
            {
                Text = Loc.GetString(ent.Comp.LightOn ? "weapon-module-verb-light-off" : "weapon-module-verb-light-on"),
                Act = () => SetLight(ent, !ent.Comp.LightOn),
            });
        }
    }

    public void SetLaser(Entity<WeaponModuleSlotsComponent> ent, bool on)
    {
        ent.Comp.LaserOn = on && ent.Comp.HasLaser;
        Dirty(ent);
    }

    public void SetLight(Entity<WeaponModuleSlotsComponent> ent, bool on)
    {
        ent.Comp.LightOn = on && ent.Comp.HasLight;
        Dirty(ent);
        ApplyLights(ent);
    }

    private void ApplyLights(Entity<WeaponModuleSlotsComponent> ent)
    {
        foreach (var module in GetModules(ent))
        {
            if (!module.Comp.Light)
                continue;

            _light.SetEnabled(module, ent.Comp.LightOn);
            UpdateLightOcclusion(module);
        }
    }

    private void UpdateLightOcclusion(EntityUid module)
    {
        if (_net.IsClient)
            return;

        var occluded = false;
        var current = module;
        while (Container.TryGetContainingContainer(current, out var container))
        {
            if (container.OccludesLight)
            {
                occluded = true;
                break;
            }

            current = container.Owner;
        }

        _light.SetContainerOccluded(module, occluded);
    }

    private void OnWeaponMoved<T>(Entity<WeaponModuleSlotsComponent> ent, ref T args) where T : ContainerModifiedMessage
    {
        if (!ent.Comp.HasLight)
            return;

        foreach (var module in GetModules(ent))
        {
            if (module.Comp.Light)
                UpdateLightOcclusion(module);
        }
    }

    private void OnModuleDetached(EntityUid module)
    {
        if (TryComp<WeaponModuleComponent>(module, out var comp) && comp.Light)
            _light.SetEnabled(module, false);

        foreach (var nested in GetModules(module))
        {
            if (nested.Comp.Light)
                _light.SetEnabled(nested, false);
        }
    }

    [SubscribeLocalEvent]
    private void OnGetMeleeDamage(Entity<WeaponModuleSlotsComponent> ent, ref GetMeleeDamageEvent args)
    {
        foreach (var module in GetModules(ent))
        {
            if (module.Comp.MeleeDamage != null)
                args.Damage += module.Comp.MeleeDamage;
        }
    }
}
