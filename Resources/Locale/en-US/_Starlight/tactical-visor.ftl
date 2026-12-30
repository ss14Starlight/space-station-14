# Visor controls
tactical-visor-model-a = FV-22-A
tactical-visor-model-b = FV-22-B
tactical-visor-wear-first = Equip the visor to power it on.
tactical-visor-emp-lockout = The visor's electronics are still recovering from the pulse.
tactical-visor-enable-filter = Enable phosphor filter
tactical-visor-disable-filter = Disable phosphor filter

# Wearer display
tactical-visor-terminal = FIELD/OS · LOCAL
tactical-visor-terminal-linked = FIELD/OS · LINKED
tactical-visor-terminal-jammed = FIELD/OS · JAMMED
tactical-visor-boot = STARTING OPTICS
tactical-visor-id = ID
tactical-visor-role-label = ROLE
tactical-visor-unregistered = Unregistered
tactical-visor-no-assignment = No assignment
tactical-visor-no-squad = No squad
tactical-visor-role-pending = Connecting…
tactical-visor-no-signal = No signal
tactical-visor-position = MAP  X { $x }   Y { $y }
tactical-visor-no-fix = MAP  NO FIX
tactical-visor-cell = CELL { $charge }%
tactical-visor-no-cell = NO CELL

# Squad display
tactical-visor-squad-header = SQUAD LINK · { $count }/{ $max }
tactical-visor-managed-header = SQUAD { $squad } · { $count }/{ $max }
tactical-visor-awaiting-members = Awaiting squadmates
tactical-visor-squad-connecting = Acquiring squad signal…
tactical-visor-jammed = Squad signal jammed.
tactical-visor-squad-range = { $meters } m
tactical-visor-squad-triage =
    { $condition ->
        [Hurt] HURT
        [Critical] CRIT
        [Dead] DEAD
       *[other] UNKNOWN
    }
tactical-visor-squad-offline = OFFLINE
tactical-visor-squad-other-map = OFF MAP
tactical-visor-nameplate-alert = { $status } · { $name }

# Squad roles and designations
tactical-visor-assign-roles = Assign squad roles
tactical-visor-roles-title = Field/OS · Squad roles
tactical-visor-role-member-slot = { $name } (link { $slot })
tactical-visor-role-member-status =
    { $condition ->
        [Healthy] { $name } · Healthy
        [Hurt] { $name } · Hurt
        [Critical] { $name } · Critical
        [Dead] { $name } · Dead
       *[other] { $name } · No health reading
    }
tactical-visor-role-name =
    { $role ->
        [Captain] Captain
        [SquadLeader] Squad Leader
        [FireteamLeader] FTL
        [Frontline] Frontline
        [Support] Support
        [Medic] Medic
       *[Member] Member
    }
tactical-visor-role-badge =
    { $role ->
        [Captain] CPT
        [SquadLeader] SL
        [FireteamLeader] FTL
        [Frontline] FRT
        [Support] SUP
        [Medic] MED
       *[Member] MBR
    }
tactical-visor-unit-code = { $platoon }-{ $squad }{ $team }
tactical-visor-officer-designation = { $platoon }-{ $code } { $role }
tactical-visor-position-role = { $unit } · { $role }
tactical-visor-fireteam = Fireteam { $team }
tactical-visor-fireteam-badge = { $team } { $badge }
tactical-visor-officer =
    { $officer ->
        [PlatoonCommander] PltCO
        [PlatoonSergeant] PltSgt
        [PlatoonMedic] PltMed
       *[None] None
    }

# Field pairing
tactical-visor-link-id = { $name } ({ $job })
tactical-visor-link-success = Your ID reads { $local }. Linked to { $peer }.
tactical-visor-link-already = Already linked. Your ID reads { $local }. Peer ID reads { $peer }.
tactical-visor-link-check-cell = Your ID reads { $local }. Linked to an offline visor. Check its power cell.
tactical-visor-link-awaiting-power = Your ID reads { $local }. Linked. The other wearer must turn their visor on.
tactical-visor-link-other-squad = That visor already belongs to another squad.
tactical-visor-link-incompatible = The { tactical-visor-model-a } and { tactical-visor-model-b } use incompatible squad networks.
tactical-visor-link-full = All { $max } squad links are in use.
tactical-visor-link-emp = The link failed. A visor is recovering from an EMP.
tactical-visor-link-managed = This visor is registered. Use its administration console to change squads or release it for multitool pairing.
tactical-visor-leave = Leave visor squad
tactical-visor-left = Visor disconnected from the squad.
tactical-visor-link-offline = Offline
tactical-visor-roster-entry = { $role } · { $id }

# Visor administration
tactical-visor-unassigned = Unassigned
tactical-visor-console-title = Visor administration
tactical-visor-console-hint = Tap this console with a visor to register it.
tactical-visor-console-loading = Retrieving visor assignments…
tactical-visor-console-refresh = Refresh
tactical-visor-console-sync-failed = No response. Press Refresh to retry.
tactical-visor-console-registered-count = Registered visors · { $count }
tactical-visor-console-registered = Visor #{ $number } is registered at this console.
tactical-visor-power-hint = Your visor is off. Use “Toggle tactical visor” to share your position and condition with your squad.
tactical-visor-console-tag = The registration tag reads #{ $number }.
tactical-visor-console-no-power = The registration reader has no power.
tactical-visor-console-unit = #{ $number } · { $name }
tactical-visor-console-model = { $model } · { $visor }
tactical-visor-console-squad-label = Squad assignment
tactical-visor-console-role-label = Role
tactical-visor-console-squad = Squad { $number }
tactical-visor-console-new-squad = Create squad
tactical-visor-console-new-platoon = Create platoon { $number }
tactical-visor-console-add-squad = New squad in platoon { $number }
tactical-visor-console-unit-heading = Platoon { $platoon } · Squad { $squad }
tactical-visor-console-command-heading = Platoon { $platoon } · Command
tactical-visor-console-fireteam-label = Fireteam
tactical-visor-console-lock = Lock to console
tactical-visor-console-lock-hint = Only this console can change this visor’s role, fireteam or squad while locked.
tactical-visor-console-locked = This visor’s assignment is locked to its administration console.
tactical-visor-console-officer-label = Platoon appointment
tactical-visor-console-officer-hint = Each platoon has one commander, one sergeant and one medic. An appointment transfers the title from its current holder.
tactical-visor-console-release = Release visor
tactical-visor-console-confirm-release = Confirm release
