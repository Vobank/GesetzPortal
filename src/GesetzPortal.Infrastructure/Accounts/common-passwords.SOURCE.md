# Список частых паролей (D73, 10.11.2026)

`common-passwords.txt` — пароли **длиной от 10 знаков** из списка «100k most used passwords» Национального центра
кибербезопасности Великобритании (NCSC; список составлен по данным Have I Been Pwned) в сборке **SecLists**:

- источник: https://github.com/danielmiessler/SecLists — `Passwords/Common-Credentials/100k-most-used-passwords-NCSC.txt`
  (скачан 10.11.2026 одним запросом, robots.txt у raw.githubusercontent.com нет; решение владельца 10.11.2026 — «разрешаю
  скачать список из открытого источника с понятной лицензией»);
- лицензия SecLists — MIT (Copyright (c) 2018 Daniel Miessler);
- обработка: только строки от 10 знаков (короче пароль и так не принимается), нижний регистр, без повторов, без строк в
  кодировке `$hex[...]` и не-ASCII — 9 111 строк.

Проверка идёт только на нашем сервере (`AccountPasswordValidator`): пароль никуда не отправляется.
