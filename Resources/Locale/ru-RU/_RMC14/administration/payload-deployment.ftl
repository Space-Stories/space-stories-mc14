rmc-payload-deployment-button = Орбитальный сброс / Десантирование
rmc-payload-deployment-title = Развёртывание груза
rmc-payload-deployment-type = Тип доставки
rmc-payload-deployment-manifest = Манифест
rmc-payload-deployment-add-manifest = Добавить манифест
rmc-payload-deployment-remove-manifest = Удалить манифест
rmc-payload-deployment-pop-out = Открепить
rmc-payload-deployment-manifest-name = Имя манифеста
rmc-payload-deployment-manifest-name-placeholder = Необязательное имя...
rmc-payload-deployment-manifest-number = Манифест { $number }
rmc-payload-deployment-unknown-manifest = Неизвестный манифест
rmc-payload-deployment-all-manifests = все { $count } манифестов
rmc-payload-deployment-map-id = Карта { $id }
rmc-payload-deployment-orbital = Орбитальный сброс
rmc-payload-deployment-paradrop = Десантирование
rmc-payload-deployment-arrival-spacing = Интервал прибытия
rmc-payload-deployment-arrival-spacing-variation = Разброс интервала прибытия (±)
rmc-payload-deployment-launch-selected = Запустить выбранные
rmc-payload-deployment-launch-all = Запустить все
rmc-payload-deployment-manifest-summary = { $manifest }: { $payload } сущностей груза (всего { $total })
rmc-payload-deployment-result-success = Успешно подготовлено { $manifests ->
    [one] один манифест развёртывания
    [few] { $manifests } манифеста развёртывания
    *[other] { $manifests } манифестов развёртывания
  }.
rmc-payload-deployment-result-invalid-payload = { $manifest } содержит недопустимую или недоступную сущность груза.
rmc-payload-deployment-result-invalid-prototype = { $manifest } содержит недопустимый прототип для этого типа доставки.
rmc-payload-deployment-result-invalid-settings = { $manifest } имеет недопустимые настройки развёртывания.
rmc-payload-deployment-result-invalid-target = { $manifest } не имеет допустимой целевой сетки.
rmc-payload-deployment-result-insufficient-tiles = { $manifest } смог назначить места посадки только для { $assigned } из { $requested } доставок.
rmc-payload-deployment-result-preparation-failed = { $manifest } не смог подготовить свои орбитальные капсулы.
rmc-payload-deployment-result-failed = Развёртывание не удалось подготовить.
rmc-payload-deployment-result-empty = Добавьте груз в каждый запускаемый манифест и выберите допустимую карту.
rmc-payload-deployment-confirm-title = Подтверждение развёртывания груза
rmc-payload-deployment-confirm-text = Запустить { $payload } сущностей груза из { $selection } с помощью { $type }?
rmc-payload-deployment-confirm = Запустить
rmc-payload-deployment-cancel = Отмена
rmc-payload-deployment-cross-map-title = Добавить груз с другой карты
rmc-payload-deployment-cross-map-text = Одна или несколько выбранных ближайших сущностей записаны на другой карте, отличной от вашего текущего местоположения. Всё равно добавить их?
rmc-payload-deployment-add-anyway = Всё равно добавить

rmc-payload-deployment-payload-sources = Источники груза
rmc-payload-deployment-nearby-tab = Рядом
rmc-payload-deployment-player-tab = Под управлением игроков
rmc-payload-deployment-prototype-tab = Прототипы
rmc-payload-deployment-nearby-radius = Радиус поиска
rmc-payload-deployment-refresh = Обновить
rmc-payload-deployment-search-entities = Поиск ближайших сущностей...
rmc-payload-deployment-search-player-controlled = Поиск сущностей под управлением игроков...
rmc-payload-deployment-search-prototypes = Поиск прототипов по имени, ID или суффиксу...
rmc-payload-deployment-select-all = Выбрать все
rmc-payload-deployment-deselect-all = Снять выбор со всех
rmc-payload-deployment-add-selected = Добавить выбранные
rmc-payload-deployment-quantity = Количество
rmc-payload-deployment-add-prototype = Добавить прототип
rmc-payload-deployment-payload-manifest = Манифест груза
rmc-payload-deployment-remove-selected = Удалить выбранные
rmc-payload-deployment-clear-manifest = Очистить манифест
rmc-payload-deployment-landing = Посадка
rmc-payload-deployment-map = Карта
rmc-payload-deployment-raw-coordinates = Использовать сырые координаты карты
rmc-payload-deployment-raw-coordinates-tooltip = Использовать координаты карты движка вместо координат дальномера. Требуется для карт без планетарного смещения координат.
rmc-payload-deployment-x = Координата X
rmc-payload-deployment-y = Координата Y
rmc-payload-deployment-use-current-position = Использовать текущее положение
rmc-payload-deployment-landing-radius = Радиус зоны посадки
rmc-payload-deployment-landing-tiles = { $tiles ->
    [one] 1 клетка
    [few] { $tiles } клетки
    *[other] { $tiles } клеток
  }
rmc-payload-deployment-ignore-paradrop-restrictions = Игнорировать ограничения зоны десантирования
rmc-payload-deployment-ignore-paradrop-restrictions-tooltip = Разрешает зоны с крышей или ограниченные зоны, но по-прежнему отклоняет космос и физически заблокированные клетки.
rmc-orbital-drop-use-pods = Использовать капсулы
rmc-orbital-drop-use-pods-tooltip = Помещает груз в капсулы. Если отключено, каждая сущность груза сбрасывается напрямую.
rmc-orbital-drop-pod-count = Количество капсул
rmc-payload-deployment-timing = Время
rmc-payload-deployment-arrival-delay = Задержка прибытия
rmc-payload-deployment-drop-duration = Длительность падения
rmc-orbital-drop-open-delay = Открыть после приземления
rmc-payload-deployment-launch-interval = Интервал запуска
rmc-orbital-drop-use-parachute = Использовать парашюты
rmc-orbital-drop-use-parachute-tooltip = Эта опция только косметическая.
rmc-orbital-drop-show-landing-warning = Показывать предупреждение о посадке
