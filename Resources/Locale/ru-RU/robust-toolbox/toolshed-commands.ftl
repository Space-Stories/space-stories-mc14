command-help-usage =
    Использование:
command-help-invertible =
    Поведение этой команды можно инвертировать с помощью префикса "not".
command-description-tpto =
    Телепортирует указанные сущности к целевой сущности.
command-description-player-list =
    Возвращает список всех сессий игроков.
command-description-player-self =
    Возвращает текущую сессию игрока.
command-description-player-imm =
    Возвращает сессию, связанную с игроком, переданным в аргументе.
command-description-player-entity =
    Возвращает сущности переданных сессий.
command-description-self =
    Возвращает текущую прикреплённую сущность.
command-description-physics-velocity =
    Возвращает скорость переданных сущностей.
command-description-physics-angular-velocity =
    Возвращает угловую скорость переданных сущностей.
command-description-buildinfo =
    Предоставляет информацию о сборке игры.
command-description-cmd-list =
    Возвращает список всех команд для этой стороны.
command-description-explain =
    Объясняет указанное выражение, выводя описания и сигнатуры команд. Работает только для корректных выражений; не может объяснить команды, которые не удалось распарсить.
command-description-search =
    Ищет указанное значение во входных данных.
command-description-stopwatch =
    Измеряет время выполнения указанного выражения.
command-description-types-consumers =
    Возвращает все команды, способные принимать указанный тип.
command-description-types-tree =
    Инструмент отладки, возвращающий все типы, к которым интерпретатор команд может привести входное значение.
command-description-types-gettype =
    Возвращает тип входного значения.
command-description-types-fullname =
    Возвращает полное имя входного типа согласно CoreCLR.
command-description-as =
    Приводит входное значение к указанному типу.
    По сути является подсказкой типа, если вы знаете тип, а интерпретатор — нет.
command-description-count =
    Подсчитывает количество элементов на входе и возвращает целое число.
command-description-map =
    Применяет указанный блок к каждому элементу на входе.
command-description-select =
    Выбирает N объектов или N% объектов из входных данных.
    Команду также можно инвертировать с помощью not, чтобы выбрать всё, кроме N объектов.
command-description-comp =
    Возвращает указанный компонент у входных сущностей, отбрасывая сущности без этого компонента.
command-description-delete =
    Удаляет входные сущности.
command-description-ent =
    Возвращает сущность по указанному ID.
command-description-entities =
    Возвращает все сущности на сервере.
command-description-paused =
    Фильтрует входные сущности по тому, поставлены ли они на паузу.
command-description-with =
    Фильтрует входные сущности по наличию указанного компонента.
command-description-fuck =
    Выбрасывает исключение.
command-description-ecscomp-listty =
    Выводит список всех зарегистрированных типов компонентов.
command-description-cd =
    Меняет текущую директорию сессии на указанный относительный или абсолютный путь.
command-description-ls-here =
    Выводит содержимое текущей директории.
command-description-ls-in =
    Выводит содержимое указанного относительного или абсолютного пути.
command-description-methods-get =
    Возвращает все методы, связанные с входным типом.
command-description-methods-overrides =
    Возвращает все методы, переопределённые у входного типа.
command-description-methods-overridesfrom =
    Возвращает все методы, переопределённые от указанного типа у входного типа.
command-description-cmd-moo =
    Задаёт важные вопросы.
command-description-cmd-descloc =
    Возвращает строку локализации для описания команды.
command-description-cmd-getshim =
    Возвращает обёртку выполнения (execution shim) команды.
command-description-help =
    Предоставляет краткий обзор использования toolshed.
command-description-ioc-registered =
    Возвращает все типы, зарегистрированные в IoCManager в текущем потоке (обычно игровом).
command-description-ioc-get =
    Получает экземпляр регистрации IoC.
command-description-loc-tryloc =
    Пытается получить строку локализации, возвращая null при неудаче.
command-description-loc-loc =
    Получает строку локализации, возвращая нелокализованную строку при неудаче.
command-description-physics-angular_velocity =
    Возвращает угловую скорость указанных сущностей.
command-description-vars =
    Выводит список всех переменных, заданных в этой сессии.
command-description-any =
    Возвращает true, если во входных данных есть хотя бы одно значение, иначе false.
command-description-contains =
    Возвращает, содержит ли входная последовательность указанное значение.
command-description-ArrowCommand =
    Присваивает входное значение переменной.
command-description-isempty =
    Возвращает true, если входные данные пусты, иначе false.
command-description-isnull =
    Возвращает true, если входное значение равно null, иначе false.
command-description-unique =
    Фильтрует входную последовательность по уникальности, удаляя повторяющиеся значения.
command-description-where =
    Принимает входную последовательность IEnumerable<T> и блок с сигнатурой T -> bool, определяющий, должно ли каждое значение попасть в выходную последовательность.
command-description-do =
    Обратная совместимость с BQL: применяет указанные старые команды ко входной последовательности.
command-description-named =
    Фильтрует входные сущности по их имени с помощью регулярного выражения ^selector$.
command-description-prototyped =
    Фильтрует входные сущности по их прототипу.
command-description-nearby =
    Создаёт новый список всех сущностей поблизости от входных в указанном радиусе.
command-description-first =
    Возвращает первый элемент указанной последовательности.
command-description-splat =
    "Разворачивает" (splat) блок, значение или переменную, создавая N его копий в списке.
command-description-val =
    Приводит указанное значение, блок или переменную к указанному типу. В основном это обходной путь для текущих ограничений переменных.
command-description-var =
    Возвращает содержимое указанной переменной. Пытается автоматически вывести тип переменной. Для составных команд, изменяющих переменную, может потребоваться использовать команду 'val'.
command-description-actor-controlled =
    Фильтрует сущности по тому, управляются ли они в данный момент игроком.
command-description-actor-session =
    Возвращает сессии, связанные с входными сущностями.
command-description-physics-parent =
    Возвращает родительскую сущность (или сущности) входных сущностей.
command-description-emplace =
    Выполняет указанный блок для каждого входного элемента, помещая значение в переменную $value внутри блока.
    Для сущностей также выделяет $wx, $wy, $proto, $desc, $name и $paused.
    Может также выделять поля для других типов — см. документацию соответствующего типа.
command-description-AddCommand =
    Выполняет числовое сложение.
command-description-SubtractCommand =
    Выполняет числовое вычитание.
command-description-MultiplyCommand =
    Выполняет числовое умножение.
command-description-DivideCommand =
    Выполняет числовое деление.
command-description-min =
    Возвращает минимум из двух значений.
command-description-max =
    Возвращает максимум из двух значений.
command-description-BitAndCommand =
    Выполняет побитовое И (AND).
command-description-bitor =
    Выполняет побитовое ИЛИ (OR).
command-description-BitXorCommand =
    Выполняет побитовое исключающее ИЛИ (XOR).
command-description-neg =
    Инвертирует знак входного значения.
command-description-GreaterThanCommand =
    Выполняет сравнение «больше», x > y.
command-description-LessThanCommand =
    Выполняет сравнение «меньше», x < y.
command-description-GreaterThanOrEqualCommand =
    Выполняет сравнение «больше или равно», x >= y.
command-description-LessThanOrEqualCommand =
    Выполняет сравнение «меньше или равно», x <= y.
command-description-EqualCommand =
    Выполняет сравнение на равенство, возвращая true, если значения равны.
command-description-NotEqualCommand =
    Выполняет сравнение на неравенство, возвращая true, если значения не равны.
command-description-append =
    Добавляет значение в конец входной последовательности.
command-description-DefaultIfNullCommand =
    Заменяет входное значение значением по умолчанию для типа, если оно равно null (только для значимых типов, не объектов).
command-description-OrValueCommand =
    Если входное значение равно null, использует указанное альтернативное значение.
command-description-DebugPrintCommand =
    Прозрачно выводит указанное значение для отладочной печати внутри команды.
command-description-i =
    Целочисленная константа.
command-description-f =
    Константа с плавающей точкой (float).
command-description-s =
    Строковая константа.
command-description-b =
    Логическая константа (bool).
command-description-join =
    Объединяет две последовательности в одну.
command-description-reduce =
    Используя указанный блок как редьюсер, сворачивает последовательность в одно значение.
    Левый операнд блока подразумевается, а правый хранится в $value.
command-description-rep =
    Повторяет входное значение N раз, формируя последовательность.
command-description-take =
    Берёт N значений из входной последовательности.
command-description-spawn-at =
    Создаёт сущность по указанным координатам.
command-description-spawn-on =
    Создаёт сущность на указанной сущности, по её координатам.
command-description-spawn-in =
    Создаёт сущность в указанном контейнере указанной сущности, выкладывая её по координатам, если она не помещается.
command-description-spawn-attached =
    Создаёт сущность, прикреплённую к указанной сущности, в координатах (0 0) относительно неё.
command-description-mappos =
    Возвращает координаты сущности относительно её текущей карты.
command-description-pos =
    Возвращает координаты сущности.
command-description-tp-coords =
    Телепортирует указанные сущности по целевым координатам.
command-description-tp-to =
    Телепортирует указанные сущности к целевой сущности.
command-description-tp-into =
    Телепортирует указанные сущности «внутрь» целевой сущности, прикрепляя в (0 0) относительно неё.
command-description-comp-get =
    Получает указанный компонент у указанной сущности.
command-description-comp-add =
    Добавляет указанный компонент к указанной сущности.
command-description-comp-ensure =
    Гарантирует наличие указанного компонента у указанной сущности.
command-description-comp-has =
    Проверяет, есть ли у указанной сущности указанный компонент.
command-description-AddVecCommand =
    Прибавляет скаляр (одно значение) к каждому элементу на входе.
command-description-SubVecCommand =
    Вычитает скаляр (одно значение) из каждого элемента на входе.
command-description-MulVecCommand =
    Умножает каждый элемент на входе на скаляр (одно значение).
command-description-DivVecCommand =
    Делит каждый элемент на входе на скаляр (одно значение).
command-description-rng-to =
    Возвращает число между входным значением (включительно) и аргументом (не включительно).
command-description-rng-from =
    Возвращает число между аргументом (включительно) и входным значением (не включительно).
command-description-rng-prob =
    Возвращает логическое значение на основе входной вероятности/шанса (от 0 до 1).
command-description-sum =
    Вычисляет сумму входных значений.
command-description-bin =
    «Группирует» (bins) входные данные, подсчитывая, сколько раз встречается каждый уникальный элемент.
command-description-extremes =
    Возвращает два крайних конца списка, чередуя их.
command-description-sortby =
    Сортирует входные данные по возрастанию вычисленного ключа.
command-description-sortmapby =
    Сортирует входные данные по возрастанию вычисленного ключа, заменяя значения вычисленными ключами.
command-description-sort =
    Сортирует входные данные по возрастанию.
command-description-sortdownby =
    Сортирует входные данные по убыванию вычисленного ключа.
command-description-sortmapdownby =
    Сортирует входные данные по убыванию вычисленного ключа, заменяя значения вычисленными ключами.
command-description-sortdown =
    Сортирует входные данные по убыванию.
command-description-iota =
    Возвращает список чисел от 1 до N.
command-description-to =
    Возвращает список чисел от N до M.
command-description-curtick =
    Текущий игровой тик.
command-description-curtime =
    Текущее игровое время (TimeSpan).
command-description-realtime =
    Текущее реальное время с момента запуска (TimeSpan).
command-description-servertime =
    Текущее игровое время сервера или ноль, если мы и есть сервер (TimeSpan).
command-description-replace =
    Заменяет входные сущности на указанный прототип, сохраняя позицию и поворот (и ничего более).
command-description-allcomps =
    Возвращает все компоненты на указанной сущности.
command-description-entitysystemupdateorder-tick =
    Выводит порядок обновления систем сущностей по тикам.
command-description-entitysystemupdateorder-frame =
    Выводит порядок обновления систем сущностей по кадрам.
command-description-more =
    Выводит содержимое $more, т. е. всё лишнее, что Toolshed не вывел из последней команды.
command-description-ModulusCommand =
    Вычисляет модуль (остаток от деления) двух значений.
    Подробности для конкретного типа см. в документации C#.
command-description-ModVecCommand =
    Выполняет операцию взятия остатка над входными данными с указанным постоянным правым операндом.
command-description-BitAndNotCommand =
    Выполняет побитовое И-НЕ (AND-NOT) над входными данными.
command-description-bitornot =
    Выполняет побитовое ИЛИ-НЕ (OR-NOT) над входными данными.
command-description-BitXnorCommand =
    Выполняет побитовое исключающее ИЛИ-НЕ (XNOR).
command-description-BitNotCommand =
    Выполняет побитовое НЕ (NOT) над входным значением.
command-description-abs =
    Вычисляет абсолютное значение (убирает знак).
command-description-average =
    Вычисляет среднее арифметическое входных данных.
command-description-bibytecount =
    Возвращает размер входного значения в байтах, если оно реализует IBinaryInteger.
    Это НЕ sizeof.
command-description-shortestbitlength =
    Возвращает минимальное количество бит, необходимое для представления входного значения.
command-description-countleadzeros =
    Подсчитывает количество ведущих двоичных нулей во входном значении.
command-description-counttrailingzeros =
    Подсчитывает количество завершающих двоичных нулей во входном значении.
command-description-fpi =
    пи (3.14159...) как float.
command-description-fe =
    e (2.71828...) как float.
command-description-ftau =
    тау (6.28318...) как float.
command-description-fepsilon =
    Значение epsilon для float, ровно 1.4e-45.
command-description-dpi =
    пи (3.14159...) как double.
command-description-de =
    e (2.71828...) как double.
command-description-dtau =
    тау (6.28318...) как double.
command-description-depsilon =
    Значение epsilon для double, ровно 4.9406564584124654E-324.
command-description-hpi =
    пи (3.14...) как half.
command-description-he =
    e (2.71...) как half.
command-description-htau =
    тау (6.28...) как half.
command-description-hepsilon =
    Значение epsilon для half, ровно 5.9604645E-08.
command-description-floor =
    Округляет входное значение вниз (к нулю).
command-description-ceil =
    Округляет входное значение вверх (от нуля).
command-description-round =
    Округляет входное значение.
command-description-trunc =
    Отбрасывает дробную часть входного значения.
command-description-round2frac =
    Округляет входное значение до указанного числа знаков после запятой.
command-description-exponentbytecount =
    Возвращает количество байт, необходимое для хранения экспоненты.
command-description-significandbytecount =
    Возвращает количество байт, необходимое для хранения мантиссы.
command-description-significandbitcount =
    Возвращает точную битовую длину мантиссы.
command-description-exponentshortestbitcount =
    Возвращает минимальное количество бит для хранения экспоненты.
command-description-stepnext =
    Переходит к следующему значению с плавающей точкой, прибавляя единицу к мантиссе с переносом.
command-description-stepprev =
    Переходит к предыдущему значению с плавающей точкой, вычитая единицу из мантиссы с переносом.
command-description-checkedto =
    Преобразует входной числовой тип в целевой, выдавая ошибку при невозможности.
command-description-saturateto =
    Преобразует входной числовой тип в целевой с насыщением при выходе за диапазон.
    Например, преобразование 382 в byte даст 255 (максимальное значение byte).
command-description-truncto =
    Преобразует входной числовой тип в целевой с усечением.
    Для целых чисел это побитовое приведение с расширением знака.
command-description-iscanonical =
    Возвращает, находится ли входное значение в канонической форме.
command-description-iscomplex =
    Возвращает, является ли входное значение комплексным числом (по значению, не по типу).
command-description-iseven =
    Возвращает, является ли входное значение чётным.
    Не пакет JavaScript.
command-description-isodd =
    Возвращает, является ли входное значение нечётным.
command-description-isfinite =
    Возвращает, является ли входное значение конечным.
command-description-isimaginary =
    Возвращает, является ли входное значение чисто мнимым (без вещественной части).
command-description-isinfinite =
    Возвращает, является ли входное значение бесконечным.
command-description-isinteger =
    Возвращает, является ли входное значение целым числом (по значению, не по типу).
command-description-isnan =
    Возвращает, является ли входное значение Not a Number (NaN).
    Это специальное значение с плавающей точкой, проверка выполняется по значению, а не по типу.
command-description-isnegative =
    Возвращает, является ли входное значение отрицательным.
command-description-ispositive =
    Возвращает, является ли входное значение положительным.
command-description-isreal =
    Возвращает, является ли входное значение чисто вещественным (без мнимой части).
command-description-issubnormal =
    Возвращает, находится ли входное значение в денормализованной (sub-normal) форме.
command-description-iszero =
    Возвращает, равно ли входное значение нулю.
command-description-pow =
    Возводит левый операнд в степень правого: x^y.
command-description-sqrt =
    Вычисляет квадратный корень из входного значения.
command-description-cbrt =
    Вычисляет кубический корень из входного значения.
command-description-root =
    Вычисляет корень N-й степени из входного значения.
command-description-hypot =
    Вычисляет гипотенузу треугольника с указанными катетами A и B.
command-description-sin =
    Вычисляет синус входного значения.
command-description-sinpi =
    Вычисляет синус входного значения, умноженного на пи.
command-description-asin =
    Вычисляет арксинус входного значения.
command-description-asinpi =
    Вычисляет арксинус входного значения, умноженного на пи.
command-description-cos =
    Вычисляет косинус входного значения.
command-description-cospi =
    Вычисляет косинус входного значения, умноженного на пи.
command-description-acos =
    Вычисляет арккосинус входного значения.
command-description-acospi =
    Вычисляет арккосинус входного значения, умноженного на пи.
command-description-tan =
    Вычисляет тангенс входного значения.
command-description-tanpi =
    Вычисляет тангенс входного значения, умноженного на пи.
command-description-atan =
    Вычисляет арктангенс входного значения.
command-description-atanpi =
    Вычисляет арктангенс входного значения, умноженного на пи.
command-description-iterate =
    Итеративно применяет указанную функцию ко входному значению N раз, возвращая список результатов.
    По сути последовательное применение функции с сохранением всех промежуточных значений.
command-description-pick =
    Выбирает случайное значение из входных данных.
command-description-tee =
    Передаёт входное значение в указанный блок, игнорируя результат блока.
    Позволяет разветвить выполнение, чтобы сделать несколько операций над одним значением.
command-description-cmd-info =
    Возвращает CommandSpec для указанной команды.
    Само по себе это выведет справочное сообщение команды.
command-description-comp-rm =
    Удаляет указанный компонент у сущности.

command-description-overlay-toggle = Включить или выключить оверлей.
command-description-overlay-add = Добавить оверлей (если он ещё не существует).
command-description-overlay-remove = Удалить оверлей.
