command-description-visualize =
    Берёт входной список сущностей и помещает их в окно UI для удобного просмотра.
command-description-runverbas =
    Выполняет верб над входными сущностями от лица указанного пользователя.
command-description-acmd-perms =
    Возвращает права администратора для указанной команды, если они есть.
command-description-acmd-caninvoke =
    Проверяет, может ли указанный игрок выполнить указанную команду.
command-description-jobs-jobs =
    Возвращает все должности на станции.
command-description-jobs-job =
    Возвращает указанную должность на станции.
command-description-jobs-isinfinite =
    Возвращает true, если число слотов для должности бесконечно, иначе false.
command-description-jobs-adjust =
    Изменяет количество слотов для указанной должности.
command-description-jobs-set =
    Устанавливает количество слотов для указанной должности.
command-description-jobs-amount =
    Возвращает количество слотов для указанной должности.
command-description-laws-list =
    Возвращает список всех сущностей, связанных законами.
command-description-laws-get =
    Возвращает все законы для указанной сущности.
command-description-stations-list =
    Возвращает список всех станций.
command-description-stations-get =
    Возвращает активную станцию, только если она одна.
command-description-stations-getowningstation =
    Возвращает станцию, которой «принадлежит» (внутри которой находится) указанная сущность.
command-description-stations-grids =
    Возвращает все сетки, связанные с указанной станцией.
command-description-stations-config =
    Возвращает конфигурацию, связанную с указанной станцией, если она есть.
command-description-stations-addgrid =
    Добавляет сетку к указанной станции.
command-description-stations-rmgrid =
    Удаляет сетку из указанной станции.
command-description-stations-rename =
    Переименовывает указанную станцию.
command-description-stations-largestgrid =
    Возвращает самую большую сетку указанной станции, если она есть.
command-description-stations-rerollBounties =
    Сбрасывает все текущие заказы (bounties) станции и генерирует новый набор.
command-description-stationevent-lsprob =
    Выводит вероятность появления различных событий станции из всего пула.
command-description-stationevent-lsprobtheoretical =
    По прототипу BasicStationEventScheduler, количеству игроков и времени раунда выводит вероятность событий станции.
command-description-stationevent-prob =
    Возвращает вероятность появления одного события станции из всего пула.
command-description-admins-active =
    Возвращает список активных администраторов.
command-description-admins-all =
    Возвращает список ВСЕХ администраторов, включая находящихся в режиме деадмина.
command-description-marked =
    Возвращает значение $marked в виде List<EntityUid>.
command-description-rejuvenate =
    Полностью восстанавливает указанные сущности: лечит, снимает статусные эффекты и т. д.
command-description-tag-list =
    Выводит список тегов на указанных сущностях.
command-description-tag-with =
    Возвращает только сущности с указанным тегом из переданного списка.
command-description-tag-add =
    Добавляет тег указанным сущностям.
command-description-tag-rm =
    Удаляет тег с указанных сущностей.
command-description-tag-addmany =
    Добавляет список тегов указанным сущностям.
command-description-tag-rmmany =
    Удаляет список тегов с указанных сущностей.
command-description-polymorph =
    Превращает (полиморфит) входную сущность с использованием указанного прототипа.
command-description-unpolymorph =
    Отменяет полиморф.
command-description-solution-get =
    Получает указанный раствор с указанной сущности.
command-description-solution-adjreagent =
    Изменяет количество указанного реагента в указанном растворе.
command-description-mind-get =
    Получает разум (mind) сущности, если он есть.
command-description-mind-control =
    Передаёт управление сущностью указанному игроку.
command-description-addaccesslog =
    Добавляет запись в журнал доступа этой сущности. Обратите внимание, что это обходит стандартный лимит и проверку паузы журнала.
command-description-stationevent-simulate =
    Симулирует N раундов, в которых происходят события, и выводит количество срабатываний каждого события.
command-description-xenoartifact-list =
    Выводит список EntityUid всех заспавненных артефактов.
command-description-xenoartifact-printMatrix =
    Выводит матрицу, отображающую все рёбра между узлами.
command-description-xenoartifact-totalResearch =
    Получает все очки исследований, которые сейчас можно извлечь из артефакта.
command-description-xenoartifact-averageResearch =
    Вычисляет среднее количество очков исследований, которое принесёт полностью активированный ксеноартефакт.
command-description-xenoartifact-unlockAllNodes =
    Разблокирует все узлы артефакта.
command-description-jobboard-completeJob =
    Завершает указанное задание утилизаторов (job board) для станции.
command-description-scale-set =
    Устанавливает размер спрайта сущности в указанный масштаб (без изменения фикстуры).
command-description-scale-get =
    Получает масштаб спрайта сущности из ScaleVisualsComponent. Не учитывает прямые изменения в SpriteComponent.
command-description-scale-multiply =
    Умножает размер спрайта сущности на указанный коэффициент (без изменения фикстуры).
command-description-scale-multiplywithfixture =
    Умножает размер спрайта сущности на указанный коэффициент (включая фикстуру).
