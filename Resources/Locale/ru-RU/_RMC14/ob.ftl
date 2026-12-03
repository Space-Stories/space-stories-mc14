### OB Warnings
rmc-ob-warning-one = Небо вспыхивает огнем в направлении { $direction ->
    [NORTH] СЕВЕР
    [SOUTH] ЮГ
    [EAST] ВОСТОК
    [WEST] ЗАПАД
    [NORTHEAST] СЕВЕРО-ВОСТОК
    [NORTHWEST] СЕВЕРО-ЗАПАД
    [SOUTHEAST] ЮГО-ВОСТОК
    [SOUTHWEST] ЮГО-ЗАПАД
   *[other] { $direction }
}!
rmc-ob-warning-above-one = Небо вспыхивает прямо над вами!
rmc-ob-warning-two = Небо громче грохочет в направлении { $direction ->
    [NORTH] СЕВЕР
    [SOUTH] ЮГ
    [EAST] ВОСТОК
    [WEST] ЗАПАД
    [NORTHEAST] СЕВЕРО-ВОСТОК
    [NORTHWEST] СЕВЕРО-ЗАПАД
    [SOUTHEAST] ЮГО-ВОСТОК
    [SOUTHWEST] ЮГО-ЗАПАД
   *[other] { $direction }
}!
rmc-ob-warning-above-two = Небо над вами ревет еще громче!
rmc-ob-warning-three = БОЖЕ, НЕБО ВЗОРВЕТСЯ!!!
rmc-ob-warning-above-three = ТЫ НЕ ДОЛЖЕН БЫТЬ ЗДЕСЬ!

### Orbital Cannon Popups
rmc-ob-tray-already-loaded = Лоток уже загружен в пушку!
rmc-ob-warhead-already-loaded = Боеголовка уже загружена!
rmc-ob-cant-insert = Вы не можете вставить { $used } в { $target }!
rmc-ob-load-into-tray = Вы загружаете { $used } в { $target }!
rmc-ob-warhead-needed-before-fuel = Сначала необходимо поместить боеголовку в { $target }.
rmc-ob-too-much-fuel = { $target } не может принять больше твердого топлива!
rmc-ob-no-linked-tray = К орбитальной пушке не привязан лоток.
rmc-ob-no-ammo-chambered = В орбитальную пушку не заряжен снаряд.
rmc-ob-target-out-of-bounds = Похоже, целевая зона находится за пределами досягаемости. Пожалуйста, проверьте координаты.
rmc-ob-target-protected = Целевая зона имеет сильную биологическую защиту. Орбитальный удар не может достичь этого места.
rmc-ob-target-underground = Целевая зона находится глубоко под землей. Орбитальный удар не может достичь этого места.
rmc-ob-request-accepted = Запрос на орбитальную бомбардировку принят. Производится калибровка орбитальных пушек.
rmc-ob-launched = Орбитальная бомбардировка запущена!
rmc-ob-safety-engaged = На орбитальной пушке удалённо включена блокировка.

### Orbital Cannon Announcements
rmc-ob-launch-detected = [font size=16][color=red]Обнаружена команда запуска орбитальной бомбардировки![/color][/font]
rmc-ob-launch-area = [color=red]Команда запуска сообщает: тип боеголовки — { $warhead }. Расчетная зона поражения: { $area }[/color]
rmc-ob-ship-shudder = [color=red]Палуба корабля «Алмайер» содрогается, когда орбитальная пушка открывает огонь по колонии.[/color]
rmc-ob-squad-warning = ВНИМАНИЕ! Обнаружен баллистический трансатмосферный пуск! Покиньте опасную зону!

### Orbital Cannon Console
rmc-ui-ob-console-name = Консоль орбитальной пушки
rmc-ui-ob-console-title = УПРАВЛЕНИЕ ОРБИТАЛЬНОЙ ПУШКОЙ

### Status Sections
rmc-ui-ob-warhead-status = СОСТОЯНИЕ БОЕГОГОЛОВКИ
rmc-ui-ob-fuel-status = СОСТОЯНИЕ ТОПЛИВА
rmc-ui-ob-tray-status = СОСТОЯНИЕ ЛОТКА

### Button Labels
rmc-ui-ob-load-tray = Загрузить лоток
rmc-ui-ob-unload-tray = Выгрузить лоток
rmc-ui-ob-chamber-tray = Зарядный лоток

### Status Messages
rmc-ui-ob-warhead-none = Боеголовка не загружена!
rmc-ui-ob-warhead-loaded = Загружена { $warhead }!
rmc-ui-ob-fuel-count = Загружено { $count } топливных блоков
rmc-ui-ob-tray-chambered = Лоток заряжен, его нельзя разрядить.

rmc-ui-ob-fuel-instruction-title = ТРЕБОВАНИЯ К ТОПЛИВУ БОЕГОЛОВКИ

rmc-ui-ob-fuel-requirement = { $warhead }: { $fuel } топливных блоков.
