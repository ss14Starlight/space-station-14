## Weapon modules

weapon-module-verb-remove = Detach module
weapon-module-verb-laser-on = Turn laser on
weapon-module-verb-laser-off = Turn laser off
weapon-module-verb-light-on = Turn weapon light on
weapon-module-verb-light-off = Turn weapon light off

weapon-module-not-a-module = That is not a weapon module.
weapon-module-wrong-slot = It doesn't fit there.
weapon-module-slot-occupied = That slot is already taken.
weapon-module-needs-workbench = {CAPITALIZE(THE($module))} has to be fitted at a weapon workbench.
weapon-module-incompatible = {CAPITALIZE(THE($module))} doesn't fit {THE($gun)}.
weapon-module-no-slot = There's no free slot on it for {THE($module)}.
weapon-module-exclusive = {CAPITALIZE(THE($other))} already does the job of {THE($module)}.
weapon-module-installed = You attach {THE($module)} to {THE($gun)}.
weapon-module-removed = You detach {THE($module)} from {THE($gun)}.

weapon-module-examine-none = It has no modules attached.
weapon-module-examine-list = Modules: [color=lightblue]{$modules}[/color].
weapon-module-examine-stat-good = {$stat}: [color=lightgreen]+{$value}%[/color]
weapon-module-examine-stat-bad = {$stat}: [color=red]{$value}%[/color]
weapon-module-examine-overloaded = [color=orange]Overloaded: -{$value}% to recoil, spread recovery and handling.[/color]

weapon-module-stat-FireRate = Fire rate
weapon-module-stat-ProjectileSpeed = Bullet speed
weapon-module-stat-AngleIncrease = Recoil control
weapon-module-stat-AngleDecay = Spread recovery
weapon-module-stat-MinAngle = Accuracy
weapon-module-stat-MaxAngle = Spread cap
weapon-module-stat-CameraRecoil = Camera kick
weapon-module-stat-WieldDelay = Handling

## Slots

weapon-module-slot-muzzle = Muzzle
weapon-module-slot-optic = Optic
weapon-module-slot-mini-optic = Mini optic
weapon-module-slot-accessory = Accessory rail
weapon-module-slot-grip = Grip
weapon-module-slot-stock = Stock
weapon-module-slot-receiver-cover = Receiver cover
weapon-module-slot-handguard = Handguard
weapon-module-slot-kinetic = Modkit
weapon-module-slot-barrel = Barrel
weapon-module-slot-pistol-grip = Pistol grip
weapon-module-slot-pistol-stock = Pistol stock
weapon-module-slot-underbarrel = Underbarrel
weapon-module-slot-top-rail = Top rail
weapon-module-slot-mini-rail = Mini rail
weapon-module-slot-rail-side = Side rail
weapon-module-slot-rail-lower = Lower rail

## Workbench

weapon-workbench-slot-weapon = Weapon
weapon-workbench-no-weapon = Click the bench with a weapon, or hold one and press Insert.
weapon-workbench-no-weapon-short = No weapon in the clamp
weapon-workbench-loading = Loading...
weapon-workbench-not-a-weapon = That doesn't take modules.
weapon-workbench-eject = Take out
weapon-workbench-insert = Insert held
weapon-workbench-stats = Stats vs. bare receiver
weapon-workbench-mass-label = Module mass
weapon-workbench-mass-value = {NATURALFIXED($mass, 1)} / {NATURALFIXED($free, 1)}
weapon-workbench-mass-preview = {NATURALFIXED($mass, 1)} → {NATURALFIXED($preview, 1)} / {NATURALFIXED($free, 1)}
weapon-workbench-slot-tooltip = {$slot}: {$module}
weapon-workbench-not-overloaded = [color=#8a8a8a]Within the weight limit.[/color]
weapon-workbench-materials = Materials
weapon-workbench-remove = Detach
weapon-workbench-fit = Fit
weapon-workbench-cannot-remove = Can't be detached on this bench.
weapon-workbench-craft = Craft & fit ({$seconds}s)
weapon-workbench-drawer-title = {$slot}: modules
weapon-workbench-drawer-pick-slot = Pick a mount on the weapon.
weapon-workbench-drawer-no-weapon = No weapon in the clamp.
weapon-workbench-drawer-empty = Nothing fits here. Hold a module or load materials.
weapon-workbench-tile-installed = {$name} (fitted)
weapon-workbench-tile-held = {$name} (in your hand)
weapon-workbench-tile-unaffordable = {$name} (not enough materials)
weapon-workbench-tile-empty = Empty
weapon-workbench-tile-empty-detach = Leave empty: detach the fitted module
weapon-workbench-tile-held-occupied = {$name} (in your hand; detach the fitted module first)
weapon-workbench-tile-occupied = {$name} (detach the fitted module first)
weapon-workbench-tile-double-click = Double-click to do it.
weapon-workbench-detach-first = Detach the fitted module first: double-click the empty tile.
weapon-workbench-detail-pick-module = Click a module below to inspect it, double-click to fit or craft it. The empty tile detaches.
weapon-workbench-detail-gives = Currently gives
weapon-workbench-detail-would-give = Would change
weapon-workbench-detail-cost = Cost: {$cost}
weapon-workbench-no-effect = no stat change
weapon-workbench-mass-short = mass {$mass}
weapon-workbench-adds-overload = overloads the weapon
weapon-workbench-hold-module = Hold the module you want to fit.
weapon-workbench-no-materials = Not enough materials.
weapon-workbench-no-materials-stored = None. Click the bench with sheets to load them.
weapon-workbench-material = {$sheets} {$material}
