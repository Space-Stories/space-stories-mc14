## Strings for the "grant_connect_bypass" command.

cmd-grant_connect_bypass-desc = Временно разрешает пользователю обходить обычные проверки при подключении.
cmd-grant_connect_bypass-help = Использование: grant_connect_bypass <пользователь> [длительность в минутах]
    Временно предоставляет пользователю возможность обходить обычные ограничения при подключении.
    Обход действует только на этом игровом сервере и истекает через 1 час (по умолчанию).
    Пользователь сможет подключиться независимо от вайтлиста, паник-бункера или лимита игроков.

cmd-grant_connect_bypass-arg-user = <пользователь>
cmd-grant_connect_bypass-arg-duration = [длительность в минутах]

cmd-grant_connect_bypass-invalid-args = Ожидается 1 или 2 аргумента
cmd-grant_connect_bypass-unknown-user = Не удалось найти пользователя '{ $user }'
cmd-grant_connect_bypass-invalid-duration = Недопустимая длительность '{ $duration }'

cmd-grant_connect_bypass-success = Успешно добавлен обход для пользователя '{ $user }'
