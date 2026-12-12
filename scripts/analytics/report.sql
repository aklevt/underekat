DROP VIEW IF EXISTS
    metric_counts, report_users, per_user, m4_routes, m3_shared,
    first_link, m2_reopen, m1_saved, person_stats, saves,
    persons, coll, ev, visitor_owner, team_logins, params
    CASCADE;

CREATE TEMP VIEW params AS
SELECT (SELECT MAX(occurred_at) FROM product_events) AS as_of,
       true                                          AS include_team,
       true                                          AS only_registered,
       'Asia/Yekaterinburg'                          AS tz;

-- Исключаемые из анализа метрик логины
CREATE TEMP VIEW team_logins AS
SELECT lower(l) AS normalized_login
FROM (VALUES ('alexey'), ('vetka'), ('koteika'), ('test')) AS t(l);

-- Привязка гостевых визитов к аккаунту на том же устройстве
CREATE TEMP VIEW visitor_owner AS
SELECT visitor_id, MIN(user_id::text) AS user_id
FROM product_events
WHERE user_id IS NOT NULL
GROUP BY visitor_id
HAVING COUNT(DISTINCT user_id) = 1;

-- События с разобранными параметрами
CREATE TEMP VIEW ev AS
SELECT e.id,
       e.name,
       e.occurred_at,
       e.visitor_id,
       COALESCE(e.user_id::text, vo.user_id, 'v:' || e.visitor_id::text) AS person,
       (e.payload::jsonb ->> 'placeId')                                  AS place_id,
       (e.payload::jsonb ->> 'collectionId')                             AS collection_id,
       (e.payload::jsonb ->> 'source')                                   AS source,
       (e.payload::jsonb ->> 'routeId')                                  AS route_id
FROM product_events e
         LEFT JOIN visitor_owner vo ON vo.visitor_id = e.visitor_id;

-- Состояние подборок
CREATE TEMP VIEW coll AS
SELECT c.id::text                                                                AS id,
       c.owner_id::text                                                          AS owner_id,
       c.is_public,
       c.is_deleted,
       (SELECT COUNT(*) FROM collection_places cp WHERE cp.collection_id = c.id) AS n_places
FROM collections c;

-- Выборка пользователей
CREATE TEMP VIEW persons AS
SELECT DISTINCT ev.person
FROM ev
WHERE NOT (SELECT only_registered FROM params)
   OR ev.person IN (SELECT id::text FROM users);

-- Действия сохранения мест и чужих подборок
CREATE TEMP VIEW saves AS
SELECT ev.person, ev.occurred_at
FROM ev
         LEFT JOIN coll c ON c.id = ev.collection_id
WHERE ev.name = 'favorite_added'
   OR (ev.name = 'place_added_to_collection' AND c.owner_id = ev.person AND NOT c.is_deleted)
   OR (ev.name = 'collection_saved' AND c.is_public AND NOT c.is_deleted AND c.n_places > 0 AND
       c.owner_id <> ev.person);

-- Базовая статистика по каждому пользователю
CREATE TEMP VIEW person_stats AS
SELECT p.person,
       MIN(ev.occurred_at)                                       AS first_seen_at,
       MIN(ev.occurred_at) FILTER (WHERE ev.name = 'map_opened') AS first_open_at,
       COUNT(*)                                                  AS n_events,
       (SELECT COUNT(*) FROM saves s WHERE s.person = p.person)  AS n_saves
FROM persons p
         JOIN ev ON ev.person = p.person
GROUP BY p.person;

-- Метрика 1: сохранение в течение 7 дней после первого действия
CREATE TEMP VIEW m1_saved AS
SELECT st.person,
       (SELECT MIN(s.occurred_at) FROM saves s WHERE s.person = st.person)                            AS first_save_at,
       EXISTS (SELECT 1
               FROM saves s
               WHERE s.person = st.person
                 AND s.occurred_at BETWEEN st.first_seen_at AND st.first_seen_at + interval '7 days') AS saved_in_7d,
       (st.first_seen_at + interval '7 days' <= (SELECT as_of FROM params))                           AS week_closed
FROM person_stats st;

-- Метрика 2: повторное открытие сохраненного на 2-7 календарный день
CREATE TEMP VIEW m2_reopen AS
SELECT f.person,
       EXISTS (SELECT 1
               FROM ev
               WHERE ev.person = f.person
                 AND (ev.name = 'saved_collection_opened' OR
                      (ev.name = 'place_opened' AND ev.source = 'saved_collection'))
                 AND ev.occurred_at > f.first_save_at
                 AND (ev.occurred_at AT TIME ZONE (SELECT tz FROM params))::date
                   - (f.first_save_at AT TIME ZONE (SELECT tz FROM params))::date BETWEEN 1 AND 6) AS reopened,
       (f.first_save_at + interval '7 days' <= (SELECT as_of FROM params))                         AS window_closed
FROM (SELECT person, MIN(occurred_at) AS first_save_at FROM saves GROUP BY person) f;

-- Метрика 3: открытие отправленных подборок другими людьми
CREATE TEMP VIEW first_link AS
SELECT DISTINCT ON (person) person, occurred_at AS link_at, collection_id
FROM ev
WHERE name = 'collection_link_available'
ORDER BY person, occurred_at;

CREATE TEMP VIEW m3_shared AS
SELECT fl.person,
       fl.link_at,
       EXISTS (SELECT 1
               FROM ev o
                        JOIN ev v ON v.person = o.person
               WHERE o.name = 'shared_collection_opened'
                 AND o.collection_id = fl.collection_id
                 AND o.person <> fl.person
                 AND o.occurred_at BETWEEN fl.link_at AND fl.link_at + interval '7 days'
                 AND v.name = 'place_opened'
                 AND v.source = 'shared_link'
                 AND v.collection_id = fl.collection_id
                 AND v.occurred_at BETWEEN o.occurred_at AND fl.link_at + interval '7 days') AS link_card_viewed,
       (fl.link_at + interval '7 days' <= (SELECT as_of FROM params))                        AS window_closed
FROM first_link fl;

-- Метрика 4: переход в режим навигации после построения маршрута
CREATE TEMP VIEW m4_routes AS
SELECT r.person,
       COUNT(DISTINCT r.route_id)                                                              AS routes_built,
       COUNT(DISTINCT r.route_id) FILTER (WHERE EXISTS (SELECT 1
                                                        FROM ev n
                                                        WHERE n.person = r.person
                                                          AND n.name = 'navigation_selected'
                                                          AND n.route_id = r.route_id
                                                          AND n.occurred_at >= r.occurred_at)) AS routes_with_navigation
FROM ev r
WHERE r.name = 'route_calculated'
GROUP BY r.person;

-- Сводные показатели по каждому пользователю
CREATE TEMP VIEW per_user AS
SELECT COALESCE(u.login, p.person)                                                       AS login,
       u.role,
       COALESCE(u.normalized_login IN (SELECT normalized_login FROM team_logins), false) AS is_team,
       st.n_events,
       st.n_saves,
       st.first_seen_at,
       st.first_open_at,
       m1.saved_in_7d,
       m1.first_save_at,
       m1.week_closed,
       m2.reopened,
       m2.window_closed                                                                  AS reopen_window_closed,
       m3.link_at,
       COALESCE(m3.link_card_viewed, false)                                              AS link_card_viewed,
       m3.window_closed                                                                  AS link_window_closed,
       m4.routes_built,
       m4.routes_with_navigation,
       (COALESCE(m4.routes_with_navigation, 0) > 0)                                      AS route_navigation_used
FROM persons p
         JOIN person_stats st ON st.person = p.person
         LEFT JOIN users u ON u.id::text = p.person
         LEFT JOIN m1_saved m1 ON m1.person = p.person
         LEFT JOIN m2_reopen m2 ON m2.person = p.person
         LEFT JOIN m3_shared m3 ON m3.person = p.person
         LEFT JOIN m4_routes m4 ON m4.person = p.person;

CREATE TEMP VIEW report_users AS
SELECT *
FROM per_user
WHERE (SELECT include_team FROM params)
   OR NOT is_team;

-- Подсчет показателей для итоговой таблицы
CREATE TEMP VIEW metric_counts AS
SELECT 1                                                                 AS ord,
       'Доля открывших карту, которые сохранили место или подборку за 7 дней'
                                                                         AS metric,
       COUNT(*) FILTER (WHERE first_open_at IS NOT NULL)                 AS n,
       COUNT(*) FILTER (WHERE first_open_at IS NOT NULL AND saved_in_7d) AS k,
       COUNT(*) FILTER (WHERE first_open_at IS NOT NULL AND week_closed) AS n_closed,
       40                                                                AS goal_pct
FROM report_users
UNION ALL
SELECT 2,
       'Доля сохранивших, которые вернулись к сохраненному на 2-7 день',
       COUNT(*) FILTER (WHERE first_save_at IS NOT NULL),
       COUNT(*) FILTER (WHERE reopened),
       COUNT(*) FILTER (WHERE first_save_at IS NOT NULL AND reopen_window_closed),
       20
FROM report_users
UNION ALL
SELECT 3,
       'Доля авторов, чью подборку открыли другие и посмотрели хотя бы одну метку',
       COUNT(*) FILTER (WHERE link_at IS NOT NULL),
       COUNT(*) FILTER (WHERE link_card_viewed),
       COUNT(*) FILTER (WHERE link_at IS NOT NULL AND link_window_closed),
       30
FROM report_users
UNION ALL
SELECT 4,
       'Доля построивших маршрут, которые перешли к режиму навигации',
       COUNT(*) FILTER (WHERE routes_built > 0),
       COUNT(*) FILTER (WHERE route_navigation_used),
       COUNT(*) FILTER (WHERE routes_built > 0),
       40
FROM report_users;

-- Детализация метрик по каждому пользователю
SELECT login,
       role,
       CASE WHEN is_team THEN 'test' ELSE 'external' END                     AS user_group,
       n_events                                                                     AS events_total,
       to_char(first_seen_at AT TIME ZONE (SELECT tz FROM params), 'DD.MM HH24:MI') AS first_action_local,
       CASE WHEN saved_in_7d THEN 'yes' ELSE 'no' END                               AS saved_in_first_7d,
       n_saves                                                                      AS saves_total,
       CASE
           WHEN first_save_at IS NULL THEN '-'
           WHEN reopened THEN 'yes'
           ELSE 'no' END                                                            AS reopened_saved_day2_7,
       CASE
           WHEN link_at IS NULL THEN '-'
           WHEN link_card_viewed THEN 'yes'
           ELSE 'no' END                                                            AS link_viewed_by_others_7d,
       CASE
           WHEN routes_built IS NULL THEN '-'
           ELSE routes_with_navigation || ' of ' || routes_built END                AS routes_reaching_nav_of_built
FROM report_users
ORDER BY is_team, login;

-- Сводка метрик
WITH w AS (SELECT mc.*,
                  CASE
                      WHEN n > 0 THEN
                          ((k::float8 / n) + 3.8416 / (2 * n) -
                           1.96 * sqrt((k::float8 / n) * (1 - k::float8 / n) / n + 3.8416 / (4.0 * n * n)))
                              / (1 + 3.8416 / n)
                      END AS lo,
                  CASE
                      WHEN n > 0 THEN
                          ((k::float8 / n) + 3.8416 / (2 * n) +
                           1.96 * sqrt((k::float8 / n) * (1 - k::float8 / n) / n + 3.8416 / (4.0 * n * n)))
                              / (1 + 3.8416 / n)
                      END AS hi
           FROM metric_counts mc)
SELECT metric, result, ci_95, goal, status_preliminary, users_with_full_window
FROM (SELECT ord,
             metric,
             k || ' of ' || n || CASE WHEN n > 0 THEN ' (' || round(100.0 * k / n) || '%)' ELSE '' END AS result,
             CASE
                 WHEN n > 0 THEN round((100 * lo)::numeric) || '-' || round((100 * hi)::numeric) || '%'
                 ELSE '-' END                                                                          AS ci_95,
             '>= ' || goal_pct || '%'                                                                  AS goal,
             CASE
                 WHEN n = 0 THEN 'no data'
                 WHEN 100.0 * k / n >= goal_pct THEN 'above goal'
                 ELSE 'below goal' END                                                                 AS status_preliminary,
             n_closed || ' of ' || n                                                                   AS users_with_full_window
      FROM w
      UNION ALL
      SELECT 15,
             'Пользователи, сохранившие хотя бы одно место или подборку за 7 дней',
             k || ' users',
             '-',
             '>= 5 users',
             CASE WHEN k >= 5 THEN 'above goal' ELSE 'below goal' END,
             '-'
      FROM metric_counts
      WHERE ord = 1) x
ORDER BY ord;

-- Переходы по коротким ссылкам /s/...
SELECT e.payload::jsonb ->> 'source'                                     AS source,
       e.payload::jsonb ->> 'targetUrl'                                  AS target_url,
       COUNT(*)                                                          AS total_clicks,
       COUNT(DISTINCT e.visitor_id)                                      AS unique_visitors,
       COUNT(*) FILTER (WHERE e.payload::jsonb ->> 'device' = 'mobile')  AS mobile_clicks,
       COUNT(*) FILTER (WHERE e.payload::jsonb ->> 'device' = 'desktop') AS desktop_clicks
FROM product_events e
         JOIN ev ON ev.id = e.id
         LEFT JOIN users u ON u.id::text = ev.person
WHERE e.name = 'short_link_opened'
  AND COALESCE(u.normalized_login IN (SELECT normalized_login FROM team_logins), false) = false
GROUP BY e.payload::jsonb ->> 'source',
         e.payload::jsonb ->> 'targetUrl'
ORDER BY total_clicks DESC;
