# FTLdiskburner
cmd-ftldisk-desc = Создаёт диск с координатами ССД для перелёта на карту, на которой находится указанный EntityID
cmd-ftldisk-help = Использование: ftldisk [EntityID]

cmd-ftldisk-no-transform = У сущности { $destination } нет TransformComponent!
cmd-ftldisk-no-map = У сущности { $destination } нет карты!
cmd-ftldisk-no-map-comp = Сущность { $destination } каким-то образом находится на карте { $map } без компонента карты.
cmd-ftldisk-map-not-init = Сущность { $destination } находится на карте { $map }, которая не инициализирована! Убедитесь, что её безопасно инициализировать, и сначала инициализируйте карту, иначе игроки застрянут на месте!
cmd-ftldisk-map-paused = Сущность { $desintation } находится на карте { $map }, которая стоит на паузе! Пожалуйста, сначала снимите карту с паузы, иначе игроки застрянут на месте.
cmd-ftldisk-planet = Сущность { $desintation } находится на карте планеты { $map }, для неё потребуется точка ССД. Возможно, она уже существует.
cmd-ftldisk-already-dest-not-enabled = Сущность { $destination } находится на карте { $map }, у которой уже есть FTLDestinationComponent, но он не включён! Включите его вручную для безопасности.
cmd-ftldisk-requires-ftl-point = Сущность { $destination } находится на карте { $map }, для перелёта к которой требуется точка ССД! Возможно, она уже существует.

cmd-ftldisk-hint = netID карты
