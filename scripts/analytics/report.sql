-- psql -q --csv -v as_of=2026-12-28 -f scripts/analytics/report.sql
-- report=daily выводит события по дням, report=path с path_id выводит путь по id аккаунта, браузера или визита
-- Границы периода: period_start включительно, period_end исключительно. Срез as_of учитывает время приема событий
-- exclude_users, exclude_visitors и exclude_visits принимают массивы UUID в формате PostgreSQL
\set ON_ERROR_STOP on
\if :{?period_start}
\else
\set period_start '2026-12-13'
\endif
\if :{?period_end}
\else
\set period_end '2026-12-21'
\endif
\if :{?as_of}
\else
\set as_of 'now'
\endif
\if :{?exclude_users}
\else
\set exclude_users '{}'
\endif
\if :{?exclude_visitors}
\else
\set exclude_visitors '{}'
\endif
\if :{?exclude_visits}
\else
\set exclude_visits '{}'
\endif
\if :{?report}
\else
\set report 'metrics'
\endif
\if :{?path_id}
\else
\set path_id ''
\endif

SET TIME ZONE 'Asia/Yekaterinburg';

CREATE TEMP TABLE report_settings AS
SELECT :'period_start'::timestamptz AS period_start,
       :'period_end'::timestamptz AS period_end,
       :'as_of'::timestamptz AS as_of,
       :'exclude_users'::uuid[] AS excluded_users,
       :'exclude_visitors'::uuid[] AS excluded_visitors,
       :'exclude_visits'::uuid[] AS excluded_visits;

-- Гостевые события связываются с аккаунтом при однозначном совпадении в визите или браузере
CREATE TEMP VIEW report_events AS
WITH recorded AS (
    SELECT e.* FROM product_events e CROSS JOIN report_settings cfg
    WHERE e.recorded_at <= cfg.as_of
),
visit_users AS (
    SELECT visitor_id, visit_id, min(user_id::text)::uuid AS user_id
    FROM recorded WHERE user_id IS NOT NULL
    GROUP BY visitor_id, visit_id HAVING count(DISTINCT user_id) = 1
),
browser_users AS (
    SELECT visitor_id, min(user_id::text)::uuid AS user_id
    FROM recorded WHERE user_id IS NOT NULL
    GROUP BY visitor_id HAVING count(DISTINCT user_id) = 1
),
linked AS (
    SELECT e.*, coalesce(e.user_id, v.user_id, b.user_id) AS account_id
    FROM recorded e
    LEFT JOIN visit_users v USING (visitor_id, visit_id)
    LEFT JOIN browser_users b USING (visitor_id)
)
SELECT e.*, coalesce('user:' || e.account_id, 'visitor:' || e.visitor_id) AS actor,
       e.payload->>'placeId' AS place_id, e.payload->>'collectionId' AS collection_id,
       e.payload->>'routeId' AS route_id, e.payload->>'source' AS source
FROM linked e CROSS JOIN report_settings cfg
WHERE NOT (e.visitor_id = ANY(cfg.excluded_visitors))
  AND NOT (e.visit_id = ANY(cfg.excluded_visits))
  AND (e.account_id IS NULL OR NOT (e.account_id = ANY(cfg.excluded_users)));

SELECT :'report' = 'metrics' AS show_metrics, :'report' = 'daily' AS show_daily,
       :'report' = 'path' AS show_path \gset

\if :show_metrics
WITH saves AS MATERIALIZED (
    SELECT * FROM report_events WHERE name IN ('favorite_added', 'place_added_to_collection', 'collection_saved')
),
first_maps AS (
    SELECT actor, min(occurred_at) AS started_at FROM report_events WHERE name = 'map_opened' GROUP BY actor
),
first_saves AS (
    SELECT actor, min(occurred_at) AS started_at FROM saves GROUP BY actor
),
links AS MATERIALIZED (
    SELECT actor, collection_id, min(occurred_at) AS enabled_at FROM report_events
    WHERE name = 'collection_link_available' GROUP BY actor, collection_id
),
first_links AS (
    SELECT actor, min(enabled_at) AS started_at FROM links GROUP BY actor
),
routes AS MATERIALIZED (
    SELECT e.* FROM report_events e CROSS JOIN report_settings cfg
    WHERE e.name = 'route_calculated' AND e.occurred_at >= cfg.period_start AND e.occurred_at < cfg.period_end
),
first_routes AS (
    SELECT actor, min(occurred_at) AS started_at FROM routes GROUP BY actor
),
walks AS (
    SELECT e.* FROM report_events e CROSS JOIN report_settings cfg
    WHERE e.name = 'navigation_selected' AND e.payload->>'method' = 'walk'
      AND e.occurred_at >= cfg.period_start AND e.occurred_at < cfg.period_end
),
outcomes AS (
    SELECT 'first_save' AS metric, 40 AS target_percent, m.started_at,
           EXISTS (
               SELECT 1 FROM saves s WHERE s.actor = m.actor
               AND s.occurred_at >= m.started_at AND s.occurred_at < m.started_at + interval '7 days'
           ) AS reached
    FROM first_maps m CROSS JOIN report_settings cfg WHERE m.started_at + interval '7 days' <= cfg.as_of

    UNION ALL

    SELECT 'saved_return', 20, first.started_at, EXISTS (
        SELECT 1 FROM report_events opened JOIN saves saved ON saved.actor = opened.actor
        WHERE opened.actor = first.actor AND opened.occurred_at >= first.started_at + interval '1 day'
          AND opened.occurred_at < first.started_at + interval '7 days'
          AND saved.occurred_at < opened.occurred_at
          AND (
              (saved.name = 'collection_saved' AND saved.collection_id = opened.collection_id
                  AND opened.name = 'saved_collection_opened')
              OR (saved.name = 'favorite_added' AND saved.place_id = opened.place_id
                  AND opened.name = 'place_opened' AND opened.source = 'favorites')
              OR (saved.name = 'place_added_to_collection' AND saved.place_id = opened.place_id
                  AND saved.collection_id = opened.collection_id AND opened.name = 'place_opened'
                  AND opened.source = 'own_collection')
          )
    )
    FROM first_saves first CROSS JOIN report_settings cfg WHERE first.started_at + interval '7 days' <= cfg.as_of

    UNION ALL

    SELECT 'shared_collection_reached', 30, first.started_at, EXISTS (
        SELECT 1 FROM links link
        JOIN report_events opened ON opened.collection_id = link.collection_id AND opened.name = 'shared_collection_opened'
        JOIN report_events viewed ON viewed.collection_id = link.collection_id AND viewed.name = 'place_opened'
            AND viewed.source = 'shared_link' AND viewed.actor = opened.actor
            AND viewed.visitor_id = opened.visitor_id AND viewed.visit_id = opened.visit_id
        WHERE link.actor = first.actor AND opened.actor <> first.actor
          AND opened.occurred_at >= link.enabled_at AND viewed.occurred_at >= opened.occurred_at
          AND viewed.occurred_at < first.started_at + interval '7 days'
    )
    FROM first_links first CROSS JOIN report_settings cfg WHERE first.started_at + interval '7 days' <= cfg.as_of

    UNION ALL

    SELECT 'navigation_selected', 40, first.started_at, EXISTS (
        SELECT 1 FROM routes route
        JOIN report_events navigation ON navigation.actor = route.actor AND navigation.route_id = route.route_id
            AND navigation.visitor_id = route.visitor_id AND navigation.visit_id = route.visit_id
            AND navigation.name = 'navigation_selected' AND navigation.occurred_at >= route.occurred_at
        WHERE route.actor = first.actor
    )
    FROM first_routes first

    UNION ALL

    SELECT 'first_stop_reached', NULL, min(walk.occurred_at), bool_or(EXISTS (
        SELECT 1 FROM report_events arrival
        WHERE arrival.name = 'first_stop_reached' AND arrival.actor = walk.actor
          AND arrival.visitor_id = walk.visitor_id AND arrival.visit_id = walk.visit_id
          AND arrival.route_id = walk.route_id AND arrival.occurred_at >= walk.occurred_at
    ))
    FROM walks walk GROUP BY walk.actor
),
definitions(metric, target_percent, target_users) AS (
    VALUES ('first_save', 40, 5), ('saved_return', 20, NULL),
           ('shared_collection_reached', 30, NULL), ('navigation_selected', 40, NULL),
           ('first_stop_reached', NULL, NULL)
),
cohorts AS (
    SELECT o.metric, o.started_at::date AS cohort_date, o.reached
    FROM outcomes o CROSS JOIN report_settings cfg
    WHERE o.started_at >= cfg.period_start AND o.started_at < cfg.period_end
),
counts AS (
    SELECT metric, cohort_date, count(*) FILTER (WHERE reached) AS reached, count(*) AS eligible
    FROM cohorts GROUP BY GROUPING SETS ((metric, cohort_date), (metric))
)
SELECT d.metric, c.cohort_date, coalesce(c.reached, 0) AS reached, coalesce(c.eligible, 0) AS eligible,
       round(100.0 * c.reached / nullif(c.eligible, 0), 1) AS percent, d.target_percent,
       CASE WHEN c.cohort_date IS NULL THEN d.target_users END AS target_users
FROM definitions d LEFT JOIN counts c USING (metric)
ORDER BY d.metric, c.cohort_date NULLS FIRST;
\elif :show_daily
SELECT e.occurred_at::date AS day, e.name, count(*) AS events, count(DISTINCT e.actor) AS visitors
FROM report_events e CROSS JOIN report_settings cfg
WHERE e.occurred_at >= cfg.period_start AND e.occurred_at < cfg.period_end
GROUP BY day, e.name ORDER BY day, e.name;
\elif :show_path
SELECT occurred_at, recorded_at, actor, visitor_id, visit_id, name, payload
FROM report_events
WHERE :'path_id' IN (visitor_id::text, visit_id::text, account_id::text)
ORDER BY occurred_at, recorded_at, id;
\else
\echo 'Укажите report=metrics, daily или path'
\endif
