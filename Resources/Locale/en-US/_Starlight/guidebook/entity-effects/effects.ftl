entity-effect-guidebook-modify-solution-reagent =
    { $chance ->
        [1] { $deltasign ->
                [1] Adds
                *[-1] Removes
            }
        *[other]
            { $deltasign ->
                [1] add
                *[-1] remove
            }
    } {NATURALFIXED($amount, 2)}u of {$reagent} { $deltasign ->
        [1] to
        *[-1] from
    } the {$solution} solution
entity-effect-guidebook-regrow-doll-shell =
    { $chance ->
        [1] Regrows
        *[other] regrow
    } one piece of shell

entity-effect-guidebook-percent-health-change =
    { $chance ->
        [1] { $healsordeals ->
            [heals] Evenly heals
            [deals] Evenly deals
            *[both] Evenly modifies health by
        }
        *[other] { $healsordeals ->
            [heals] evenly heal
            [deals] evenly deal
            *[both] evenly modify health by
        }
    } { $changes }
