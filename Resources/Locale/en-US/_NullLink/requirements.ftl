roles-req-any-role-required-pass = You require any of the following roles on {$discord}: [color=limegreen]{$roles}[/color].
roles-req-any-role-required-fail = You require any of the following roles on {$discord}: [color=yellow]{$roles}[/color].

achievment-required-pass = You require the following achivements: [color=limegreen]{$achivements}[/color].
achievment-required-fail = You require the following achivements: [color=yellow]{$achivements}[/color].
achievment-hidden = hidden achievement

# formatted to be inline with job playtime requirements
requirements-playtime =
    { $tracker ->
        [Overall] You have [color=yellow]{TOSTRING($current, "0")}[/color] of the [color=lightblue]{TOSTRING($required, "0")}[/color] playtime required on the [color=yellow]{$server}[/color] server.
       *[other] You have [color=yellow]{TOSTRING($current, "0")}[/color] of the [color=lightblue]{TOSTRING($required, "0")}[/color] playtime required for {$tracker} on the [color=yellow]{$server}[/color] server.
    }

roles-req-discord-starlight = STARLIGHT

roles-req-discord-wizden = Wizden

roles-req-mentor-roles = mentor
roles-req-all-roles = staff or mentor
roles-req-ext-roles = staff, mentor, or ExtRoles
roles-req-tester-roles = alfa or beta tester (It’s no longer possible to retrieve)
roles-req-gold-event-winner = gold event winner
roles-req-staff-roles = staff
roles-req-manager-roles = --Server Leadership--
roles-req-patron-roles = patron
roles-req-carpgames-roles = Carp Games Winner
roles-req-ticketsadministrator-roles = Tickets Administrator
roles-req-first-writing-roles = First Writing Contest Winner
roles-req-senior-developer = Senior Developer
roles-req-developer = Developer
roles-req-staff-mapper = Staff Mapper

triesteport-main = TRIESTEPORT
overall = overall
