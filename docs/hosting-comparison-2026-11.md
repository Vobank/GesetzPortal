# Хостинг: сравнение под замер нагрузки (04.11.2026)

> **Только исследование: ничего не заказано и не зарегистрировано.** Все цены и условия — с официальных страниц
> провайдеров, проверено **04.11.2026** (ссылка — рядом с каждым фактом). Где проверить не удалось — **[не проверено]**;
> где цифру посчитали мы сами (например, без НДС из цены с НДС) — **[расчёт]**. Перед заказом цены сверить ещё раз.
> Более раннее сравнение — `docs/hosting-2026-11.md` (01.11.2026); что изменилось — в разделе 5.

## 0. Цены на 08.11.2026 — по поиску в интернете (задание владельца, ничего не заказано)

Владелец 08.11.2026: «Hetzner поднял цены облака в июне 2026, 4 vCPU / 8 ГБ (CPX32) теперь около €36 без НДС… текущие
цены с НДС, только поиском в интернете». Страницы провайдеров **не открывались** — только результаты поиска (сторонние
обзоры и трекеры цен, у OVH — его собственный блог). Перед заказом сверить на странице провайдера.

| Сервер 4 vCPU / 8 ГБ | Без НДС | **С НДС 19 %** | Источник и оговорки |
|---|---|---|---|
| **Hetzner Cloud CPX32** (общие ядра AMD) | €35,49 (часть источников — €35,99) | **≈ €42,23** (≈ €42,83 при €35,99) [расчёт] | Повышение 15.06.2026 для новых заказов: было €13,99 (с 01.04.2026), до того €10,49 — [northflank](https://northflank.com/blog/hetzner-cloud-server-price-increases), [wz-it](https://wz-it.com/en/blog/hetzner-price-increase-june-2026-cpx-ccx-alternatives/), [cloudtally](https://cloudtally.eu/hetzner-cloud-prices), [devshot](https://devshot.co/blog/hetzner-cloud-pricing). Дешёвые линии CX/CAX подорожали меньше, но для новых заказов почти недоступны. |
| **netcup VPS 1000 G12.5** (общие ядра) | €14,01 (1 мес.), €12,18 (12 мес.), €10,35 (24 мес.) | **≈ €16,67 / €14,49 / €12,32** [расчёт; совпадает с нашей таблицей 04.11 «с НДС»] | Трекер цен, 06.11.2026 — [netcupvoucher](https://netcupvoucher.com/blog/netcup-pricing-2026), [servercalc](https://servercalc.com/news/netcup-price-increase-2026/) (повышение 22.09.2026: VPS до +40 %, root-серверы +70–110 %). |
| netcup RS 1000 G12.5 (выделенные ядра) | ≈ €18,26 (12 мес.) — €25,00 по разным источникам | **≈ €21,73–29,75** [расчёт] | [rackdiff](https://rackdiff.com/en/provider/netcup), [valebyte](https://valebyte.com/en/blog/netcup-review-2026-the-price-performance-king-and-its-fine-print/) — данные расходятся, сверить. |
| **OVHcloud VPS-2** (4 vCore, 8 ГБ, 75 ГБ NVMe) | €9,99 (было €6,99) | **≈ €11,89** [расчёт] | Блог OVHcloud о смене цен — [blog.ovhcloud.com](https://blog.ovhcloud.com/en/posts/pricing-evolution-of-public-cloud-bare-metal-and-vps-at-ovhcloud/); ЦОД в Германии — [ovhcloud.com](https://www.ovhcloud.com/en/vps/vps-deutschland/). Один трекер пишет «sold out / deprecated» — [vpsium](https://vpsium.com/en/product/ovhcloud-vps-2), [vpsbenchmarks](https://www.vpsbenchmarks.com/hosters/ovhcloud/plans/vps-2). |

**Вывод для списка запуска:** Hetzner CPX32 теперь ≈ **€42 в месяц с НДС** (было в плане ≈ €25). netcup VPS 1000 —
≈ €17 (помесячно) или ≈ €14,50 (договор на 12 мес.); OVH VPS-2 — ≈ €12, но, возможно, уже не продаётся. Выбор (Q3) —
за владельцем; ничего не заказано.

## 1. Что нужно

По замеру нагрузки 04.11.2026 (`docs/eval/load-2026-11-04/README.md`, решение D40):

| | Ядра (vCPU) | Память | Диск (SSD/NVMe) | Для чего |
|---|---|---|---|---|
| **Старт** | 4 | 8 ГБ | 80 ГБ | до ~200 одновременно читающих, поиск ~0,3 с |
| **Рост** | 8 | 16 ГБ | 160 ГБ | до ~500–800 одновременно, база целиком в памяти |

Плюс: Linux, Docker, один публичный IPv4, серверы **в Германии**, договор обработки данных (AVV) для DSGVO.
Главная нагрузка — поиск по смыслу на процессоре (bge-m3), поэтому **выделенные ядра** дают более ровную скорость, чем
общие (на общих скорость зависит от «соседей» по физическому серверу). На сервере — `EMBEDDINGS_THREADS` = число vCPU.

Решение владельца по Q3 (01.11.2026, `docs/decisions.md`): на старте — **помесячная оплата**, годовой договор — когда
станет ясно, что проект живёт. Поэтому ниже для netcup указаны и помесячные цены.

## 2. Сравнение: старт (4 vCPU / 8 ГБ / 80 ГБ)

Цены — в месяц. «Без НДС» / «с НДС» — как на странице; второе значение посчитано по ставке 19 % **[расчёт]**.

| Провайдер, тариф | Ядра | Память / диск | Цена в месяц | Срок | Где в Германии | AVV | Копии |
|---|---|---|---|---|---|---|---|
| **Hetzner Cloud CPX32** ([стр.](https://www.hetzner.com/cloud/regular-performance)) | 4, общие (AMD) | 8 ГБ / 160 ГБ NVMe | **€35,99 без НДС** (≈ €42,83 с НДС [расчёт]); IPv4 включён, 20 ТБ трафика | почасовая оплата, не больше месячной цены | Нюрнберг (NBG1) | онлайн, бесплатно | ежедневные, 7 шт., ≈ +20 % (≈ €7,20) |
| **netcup RS 1000 G12.5** ([стр.](https://www.netcup.com/en/server/root-server/rs-1000-g12-iv-12m)) | 4, **выделенные** (AMD EPYC 9645) | 8 ГБ / 128 ГБ NVMe | **с НДС:** €25,00 (1 мес.), €21,73 (12 мес.), €18,47 (24 мес.); **+ Нюрнберг ≈ +15 %** (для 24 мес. — +€2,78) | 1, 12 или 24 мес. | Нюрнберг — только с надбавкой | онлайн, бесплатно | снимки есть; бэкапы [не проверено] |
| netcup VPS 1000 G12.5 ([стр.](https://www.netcup.com/en/server/vps/vps-1000-g12-iv-12m)) | 4, общие | 8 ГБ / 128 ГБ SSD | **с НДС:** €16,68 (1 мес.), €14,50 (12 мес.), €12,32 (24 мес.); Нюрнберг +€1,86 (для 24 мес.) | 1, 12 или 24 мес. | Нюрнберг — с надбавкой | онлайн, бесплатно | снимки есть; бэкапы [не проверено] |
| **IONOS VPS L+** ([стр.](https://www.ionos.de/server/vps)) | 4, общие | 8 ГБ / 240 ГБ NVMe | **с НДС:** €7 первые 3 мес., затем €22; установка €10 | ежемесячная отмена для VPS ([стр.](https://www.ionos.de/server/server-vergleich)); точный срок акции [не проверено] | Берлин, Франкфурт (пресс-релиз 2023 г.) — на странице сейчас только «EU» | входит в AGB с 19.07.2022 | бэкап от €0,06 за ГБ в месяц |
| OVHcloud VPS-3 ([стр.](https://www.ovhcloud.com/de/vps/compare/)) | 6, общие | 12 ГБ / 100 ГБ NVMe | **от €12,38 с НДС** | срок для этой цены [не проверено] | «ЦОД в Германии» ([стр.](https://www.ovhcloud.com/de/vps/vps-deutschland/)), город не назван (у OVH — Лимбург) | документ на сайте (2018) | ежедневная копия включена |
| DigitalOcean Basic 4 vCPU/8 GB ([стр.](https://www.digitalocean.com/pricing/droplets)) | 4, общие | 8 ГБ / 160 ГБ SSD | **$48 без налога** | почасовая | Франкфурт | в условиях сервиса (компания из США) | +20 % (раз в неделю) или +30 % (ежедневно) |
| Contabo Cloud VPS 4 ([стр.](https://contabo.com/en/vps/)) | 4, общие | 8 ГБ / 100 ГБ SSD | €4,40–5,50 при договоре на 24 мес. — с НДС или без, по странице не понять [не проверено] | от 1 мес.; при помесячном — плата за установку | **ЕС — Лотербур (Франция)**, Германия не подтверждена | онлайн, в панели | Auto Backup — цена не указана |

Не подходят по месту: **Scaleway** — только Париж, Амстердам, Варшава ([стр.](https://www.scaleway.com/en/product-availability-by-region/));
**STRATO V-Server** — на странице места: «Испания и Франция» ([стр.](https://www.strato.de/server/linux-vserver/)).

## 3. Сравнение: рост (8 vCPU / 16 ГБ / 160 ГБ)

| Провайдер, тариф | Ядра | Память / диск | Цена в месяц |
|---|---|---|---|
| Hetzner Cloud CPX42 ([стр.](https://www.hetzner.com/cloud/regular-performance)) | 8, общие | 16 ГБ / 320 ГБ | €69,99 без НДС (≈ €83,29 с НДС [расчёт]); переход с CPX32 — сменой размера в панели |
| Hetzner Cloud CCX23 ([стр.](https://www.hetzner.com/cloud/general-purpose)) | 4, выделенные | 16 ГБ / 160 ГБ | €86,49 без НДС — **сейчас «недоступен для заказа»** |
| **netcup RS 2000 G12.5** ([стр.](https://www.netcup.com/en/server/root-server/rs-2000-g12-iv-12m)) | 8, выделенные | 16 ГБ / 256 ГБ NVMe | с НДС: €46,81 (1 мес.), €40,70 (12 мес.), €34,60 (24 мес.); Нюрнберг +€5,19 (для 24 мес.) |
| netcup VPS 2000 G12.5 ([стр.](https://www.netcup.com/en/server/vps)) | 8, общие | 16 ГБ / 256 ГБ | с НДС: €30,96 (1 мес.), €26,92 (12 мес.); надбавка за Нюрнберг [не проверено] |
| IONOS VPS XL+ ([стр.](https://www.ionos.de/server/vps)) | 8, общие | 16 ГБ / 480 ГБ NVMe | с НДС: €12 первые 3 мес., затем €41; установка €10 |
| OVHcloud VPS-4 ([стр.](https://www.ovhcloud.com/de/vps/compare/)) | 8, общие | 24 ГБ / 200 ГБ NVMe | от €23,75 с НДС |
| DigitalOcean Basic 8 vCPU/16 GB ([стр.](https://www.digitalocean.com/pricing/droplets)) | 8, общие | 16 ГБ / 320 ГБ | $96 без налога |
| Contabo Cloud VPS 8 ([стр.](https://contabo.com/en/vps/)) | 8, общие | 24 ГБ / 300 ГБ SSD | €11,20–14,00 при договоре на 24 мес. [не проверено, см. выше] |

## 4. По провайдерам

### Hetzner Cloud (Германия, Гунценхаузен)
- **Плюсы:** немецкая компания, ЦОД в Нюрнберге; почасовая оплата — можно поднять сервер на день для проверки и удалить;
  размер меняется в панели. Готовый образ «Docker CE» (Ubuntu 24.04 + Docker + Compose) — выбирается вместо системы
  ([docs](https://docs.hetzner.com/cloud/apps/list/docker-ce/)). Документация на немецком и английском ([docs](https://docs.hetzner.com/)).
- **AVV:** заключается онлайн в аккаунте — `accounts.hetzner.com/account/dpa`: выбрать виды данных и группы людей,
  поставить галочку; подпись не нужна, плата не указана ([FAQ](https://docs.hetzner.com/general/general-terms-and-conditions/data-privacy-faq/)).
- **Копии:** автоматические раз в день, хранятся 7 последних ([docs](https://docs.hetzner.com/cloud/servers/backups-snapshots/overview/));
  цена на официальной странице — «от €1,198 в месяц» ([стр.](https://www.hetzner.com/cloud/regular-performance)) — это 20 %
  от самого дешёвого сервера €5,99 [расчёт]; «20 % от цены сервера» — по сторонним источникам ([t3n](https://t3n.de/news/hetzner-cloud-server-920785/)).
  Снимки — €0,0143 за ГБ в месяц. Копии вне сервера: Storage Box BX11, 1 ТБ — €3,20 без НДС, без минимального срока,
  есть разовая плата за установку (сумма на странице не показана) ([стр.](https://www.hetzner.com/storage/storage-box)).
- **Минусы:** ядра общие; дороже netcup примерно вдвое; дешёвая линейка Cost-Optimized (CX33: 4/8/80 — €8,99) и
  линейка с выделенными ядрами (CCX) сейчас «недоступны для заказа» ([CX](https://www.hetzner.com/cloud/cost-optimized),
  [CCX](https://www.hetzner.com/cloud/general-purpose)).

### netcup (Германия, Карлсруэ)
- **Плюсы:** **выделенные** ядра AMD EPYC 9645 за меньшие деньги, чем общие у Hetzner; снимки включены; без платы за
  установку; трафик без лимита (при > 3 ТБ за сутки — замедление до 300 Мбит/с) ([RS 1000](https://www.netcup.com/en/server/root-server/rs-1000-g12-iv-12m)).
  30 дней на возврат базовой платы при первом заказе (там же).
- **Важно о месте:** по умолчанию «No preference Europe» — Австрия, Германия **или Нидерланды**; чтобы точно Германия,
  нужно выбрать **Нюрнберг** — надбавка (на страницах для 24 мес.: RS 1000 +€2,78, RS 2000 +€5,19, VPS 1000 +€1,86, это
  ≈ 15 % [расчёт]) ([RS 2000](https://www.netcup.com/en/server/root-server/rs-2000-g12-iv-12m)).
- **AVV:** онлайн и бесплатно: CCP → Master Data (Stammdaten) → Order Processing → указать данные и людей → «Generate DPA»
  ([helpcenter](https://www.netcup.com/en/helpcenter/documentation/general/dpa)).
- **Минусы:** две панели (CCP — договор, SCP — сервер), выглядят старее; образа с Docker нет — ставится одной командой
  после установки Ubuntu ([образы](https://www.netcup.com/en/server/vserver-images)); на страницах предупреждение о
  задержке выдачи серверов из-за спроса; цена автоматических бэкапов на странице не указана **[не проверено]**.

### IONOS (Германия, Монтабаур/Карлсруэ)
- **Плюсы:** поддержка по телефону круглосуточно, по-немецки (+49 721 170 555) ([hilfe](https://www.ionos.de/hilfe/datenschutz/allgemeine-informationen-zur-datenschutz-grundverordnung-dsgvo/vereinbarung-zur-auftragsverarbeitung-avv-mit-ionos-abschliessen/));
  большой диск (240 ГБ на старте); Docker как приложение «в 1 клик» при заказе ([стр.](https://www.ionos.de/server/vps)).
- **AVV:** с 19.07.2022 входит в AGB — отдельно заключать не нужно, бесплатно (тот же hilfe).
- **Минусы:** ядра общие; низкая цена — только 3 месяца, потом €22 / €41; плата за установку €10; на странице VPS
  места — «EU, USA, Großbritannien», Берлин и Франкфурт названы только в пресс-релизе 2023 г.
  ([newsroom](https://www.ionos.de/newsroom/news/ionos-vps-auf-neuer-plattform-mehr-performance-und-besseres-preis-leistungsverhaeltnis/)) —
  при заказе проверить, что можно выбрать Германию **[не проверено]**. Общие AGB: без особой договорённости — минимум
  12 месяцев ([AGB](https://www.ionos.de/terms-gtc/terms/)), для VPS заявлена ежемесячная отмена — уточнить при заказе.

### OVHcloud (Франция; ЦОД в Германии — Лимбург)
- **Плюсы:** самые дешёвые тарифы с запасом памяти (VPS-3: 6 ядер / 12 ГБ — от €12,38; VPS-4: 8 / 24 ГБ — от €23,75 с НДС);
  ежедневная копия за последние сутки включена (хранится 7 дней), трафик без лимита ([стр.](https://www.ovhcloud.com/de/vps/compare/)).
- **AVV:** документ «Auftragsverarbeitungsvertrag» в списке договоров ([договоры](https://www.ovhcloud.com/de/terms-and-conditions/contracts/),
  [PDF](https://contract.eu.ovhapis.com/1.0/pdf/OVH_Data_Protection_Agreement-de.pdf)); заключается ли он автоматически с
  AGB — по странице не ясно **[не проверено]**.
- **Минусы:** ядра общие; на странице «ab» (от) — при каком сроке такая цена, не указано, а скидки OVH обычно привязаны к
  договору на 12–24 мес. с автопродлением ([docs](https://docs.ovhcloud.com/en/guides/account-and-service-management/managing-billing-payments-and-services/manage-commitments))
  **[цена без обязательства — не проверено]**; VPS-2 (4/8) — только 75 ГБ диска, меньше 80; город в Германии на странице VPS
  не назван ([стр.](https://www.ovhcloud.com/de/vps/vps-deutschland/)); панель OVH сложнее для новичка [мнение].

### DigitalOcean (США; ЦОД во Франкфурте)
- **Плюсы:** очень хорошая документация (на английском), почасовая оплата, Франкфурт ([стр.](https://www.digitalocean.com/pricing/droplets)).
- **AVV/DPA:** часть условий сервиса, отдельно не подписывается; передача данных в США — по EU-U.S. Data Privacy
  Framework, запасной вариант — стандартные договорные условия ЕС; редакция от 14.10.2026, сторона договора —
  DigitalOcean, LLC ([DPA](https://www.digitalocean.com/legal/data-processing-agreement)).
- **Минусы:** дороже всех за те же ресурсы ($48 / $96 + налог); американская компания — для немецкого правового
  сайта это лишний вопрос к юристу (Q8); копии +20–30 % к цене.

### Contabo (Германия, Мюнхен; основной ЦОД ЕС — Франция)
- **Плюсы:** очень дёшево; AVV — онлайн-мастер в панели клиента ([help](https://help.contabo.com/en/support/solutions/articles/103000274684-can-i-create-a-data-processing-agreement-with-contabo-)).
- **Минусы:** по блогу Contabo от 07.08.2026 «регион ЕС» для новых серверов — **Лотербур, Франция** (на границе с
  Германией), Нюрнберг и Мюнхен — «исторические» площадки ([блог](https://contabo.com/blog/contabo-eu-data-centers-latency-gdpr/));
  то есть Германия не гарантирована. Цены на странице читаются неоднозначно, цена Auto Backup не указана; диск на старте —
  SSD, не NVMe ([стр.](https://contabo.com/en/vps/)). Перегруженные процессоры — по отзывам **[не проверено]**.

### Коротко о не вошедших
- **Scaleway** — нет Германии (Париж, Амстердам, Варшава) ([стр.](https://www.scaleway.com/en/product-availability-by-region/));
  страница цен закрыта для автоматического чтения — цены **[не проверено]**.
- **STRATO V-Server** — 4/8/240 ГБ за €20 с НДС (акция €5), 8/16/480 за €39, установка €9, бэкапы не включены, но места —
  «Испания и Франция» ([стр.](https://www.strato.de/server/linux-vserver/)).
- **UpCloud** (Франкфурт) — официальная страница цен закрыта для автоматического чтения; по выдаче поиска с upcloud.com
  General Purpose 4 ядра / 8 ГБ — €56,5, с 16.11.2026 — €62 (глобальная цена, Франкфурт отдельно не указан) **[не проверено]**.

## 5. Что изменилось с 01.11.2026 (`docs/hosting-2026-11.md`)

- **netcup:** в прошлом сравнении для RS 2000 «€40,70 и €46,81 с НДС — цифры не сходятся». Теперь ясно: **обе цены с
  НДС** — €40,70 при договоре на 12 мес., €46,81 — при помесячном (на странице: €34,60 за 24 мес. + надбавка за 1 мес.
  €12,21 = €46,81). Без НДС при 12 мес. ≈ €34,20 [расчёт] — дешевле, чем выглядело. Новое: Нюрнберг — **за доплату**,
  иначе сервер может оказаться в Австрии или Нидерландах.
- **Hetzner:** цены те же (CPX42 €69,99, CCX23 €86,49), но CCX23 сейчас недоступен для заказа.
- **OVH:** VPS-4 тот же (€23,75), линейка теперь называется «VPS 2027».
- **IONOS:** XL+ тот же (€41 с НДС, акция первые 3 мес. — €12).
- **Contabo:** цена Cloud VPS 8 та же (€11,20 при 24 мес.), новое — основной ЦОД ЕС во Франции.

## 6. Вывод: варианты на выбор владельцу

1. **«Проще всего новичку, без обязательств» — Hetzner Cloud CPX32, Нюрнберг: €35,99 без НДС (≈ €42,83 с НДС) +
   ежедневные копии ≈ €7,20.** Почасовая оплата, образ с Docker, AVV галочкой в аккаунте, рост до CPX42 (€69,99) сменой
   размера. Минус — ядра общие и цена выше.
2. **«Самый дешёвый надёжный, выделенные ядра» — netcup RS 1000 G12.5, Нюрнберг: ≈ €28–29 с НДС помесячно** (€25,00 +
   надбавка за Нюрнберг ≈ 15 % [расчёт; надбавка при помесячном договоре — не проверено]); при договоре на 12 мес. —
   ≈ €25 [расчёт]. Поиск по смыслу будет ровнее, чем на общих ядрах. Рост — RS 2000 (8 выделенных ядер, 16 ГБ):
   €46,81 помесячно или €40,70 на 12 мес. + Нюрнберг. Минус — панель старее, Docker ставить самим (это сделает Claude Code
   по SSH), выдача сервера может задержаться.
3. **«С запасом памяти за минимум денег» — OVHcloud VPS-3 (6 ядер, 12 ГБ, 100 ГБ) от €12,38 с НДС**, ежедневная копия
   включена. Перед выбором нужно уточнить срок договора для этой цены и что сервер будет в Германии (Лимбург).
   Альтернатива с немецкой телефонной поддержкой — **IONOS VPS L+** (€22 с НДС после 3 мес. по €7, установка €10),
   но место «Германия» при заказе тоже проверить.

Предложение (решает владелец): **Hetzner CPX32 для старта** (совпадает с решением Q3 — помесячно), а когда проект
«оживёт» — сравнить с netcup RS 2000 на 12 мес. Если важнее цена и ровная скорость поиска — сразу netcup RS 1000 помесячно.

### Что сделать владельцу при выборе (сам, без действий от его имени)
1. Решить, на кого аккаунт — частное лицо или фирма/ИП (от этого зависит НДС и счёт; для AVV по DSGVO провайдер
   обычно ожидает предпринимателя — вопрос юристу, Q8).
2. Зарегистрироваться у выбранного провайдера, привязать оплату, при заказе **явно выбрать Нюрнберг** (Hetzner — NBG1,
   netcup — «Nuremberg», не «No preference Europe»), систему Ubuntu 24.04 (у Hetzner — образ «Docker CE»).
3. Сразу заключить AVV: Hetzner — `accounts.hetzner.com/account/dpa`; netcup — CCP → Stammdaten → Auftragsverarbeitung;
   сохранить PDF в `docs/legal/`.
4. Включить копии (Hetzner — Backups; netcup — снимки) и решить про копии вне сервера (D31; например Hetzner Storage Box
   €3,20 без НДС или у другого провайдера — **платно, только с согласия владельца**).
5. Передать Claude Code адрес сервера и доступ по SSH-ключу — дальше настройка по `deploy/` и `docs/deploy-plan-2026-11.md`
   (не раньше «да» владельца). На сервере: `EMBEDDINGS_THREADS` = число vCPU.

## Источники (проверено 04.11.2026)
- Hetzner: https://www.hetzner.com/cloud/regular-performance, https://www.hetzner.com/cloud/general-purpose,
  https://www.hetzner.com/cloud/cost-optimized, https://docs.hetzner.com/general/general-terms-and-conditions/data-privacy-faq/,
  https://docs.hetzner.com/cloud/servers/backups-snapshots/overview/, https://docs.hetzner.com/cloud/apps/list/docker-ce/,
  https://www.hetzner.com/storage/storage-box
- netcup: https://www.netcup.com/en/server/root-server, https://www.netcup.com/en/server/root-server/rs-1000-g12-iv-12m,
  https://www.netcup.com/en/server/root-server/rs-2000-g12-iv-12m, https://www.netcup.com/en/server/vps,
  https://www.netcup.com/en/server/vps/vps-1000-g12-iv-12m, https://www.netcup.com/en/helpcenter/documentation/general/dpa
- IONOS: https://www.ionos.de/server/vps, https://www.ionos.de/server/server-vergleich, https://www.ionos.de/terms-gtc/terms/,
  https://www.ionos.de/hilfe/datenschutz/allgemeine-informationen-zur-datenschutz-grundverordnung-dsgvo/vereinbarung-zur-auftragsverarbeitung-avv-mit-ionos-abschliessen/,
  https://www.ionos.de/newsroom/news/ionos-vps-auf-neuer-plattform-mehr-performance-und-besseres-preis-leistungsverhaeltnis/
- OVHcloud: https://www.ovhcloud.com/de/vps/compare/, https://www.ovhcloud.com/de/vps/vps-deutschland/,
  https://www.ovhcloud.com/de/terms-and-conditions/contracts/,
  https://docs.ovhcloud.com/en/guides/account-and-service-management/managing-billing-payments-and-services/manage-commitments
- DigitalOcean: https://www.digitalocean.com/pricing/droplets, https://www.digitalocean.com/legal/data-processing-agreement
- Contabo: https://contabo.com/en/vps/, https://contabo.com/blog/contabo-eu-data-centers-latency-gdpr/,
  https://help.contabo.com/en/support/solutions/articles/103000274684-can-i-create-a-data-processing-agreement-with-contabo-
- Scaleway: https://www.scaleway.com/en/product-availability-by-region/; STRATO: https://www.strato.de/server/linux-vserver/
- Сторонние (помечены в тексте): https://t3n.de/news/hetzner-cloud-server-920785/ (копии Hetzner 20 %)
