------------------------------------------------------------------------------------------------
-- SysML2.NET — PostgreSQL persistence schema, migration 0002: bounded ranges of a commit's state.
--
-- Hand-written; applies on top of 0001_initial.sql. Reference design and rationale:
-- SysML2.NET.CodeGenerator.Tests/Sql/schema.golden.sql.
------------------------------------------------------------------------------------------------

CREATE INDEX ix_data_identity_project_kind_id ON sysml2.data_identity (project_id, class_kind, id);

DROP INDEX sysml2.ix_data_identity_project_kind;

-- The rows of resolve_commit_state() after p_from in identity order (descending when p_descending),
-- at most p_limit, restricted to p_class_kinds unless NULL: O(limit x walked ancestry), not O(state).
CREATE OR REPLACE FUNCTION sysml2.resolve_commit_state_range(
    p_project_id  uuid,
    p_commit_id   uuid,
    p_from        uuid,
    p_limit       int,
    p_class_kinds smallint[],
    p_descending  boolean DEFAULT false)
RETURNS TABLE (identity_id uuid, version_id uuid, derived_id uuid)
LANGUAGE sql
STABLE
AS $$
    WITH RECURSIVE
    checkpoint AS (
        SELECT ccr.commit_id
        FROM sysml2.commit_checkpoint_registry ccr
        WHERE ccr.project_id = p_project_id AND ccr.commit_id = p_commit_id
    ),
    ancestry AS (
        SELECT c.id, c.created, (SELECT count(*) > 0 FROM checkpoint) AS at_checkpoint
        FROM sysml2.commit c
        WHERE c.id = p_commit_id

        UNION

        SELECT parent.id, parent.created,
               EXISTS (SELECT 1 FROM sysml2.commit_checkpoint_registry ccr
                       WHERE ccr.project_id = p_project_id AND ccr.commit_id = parent.id)
        FROM ancestry a
        JOIN sysml2.commit_parent cp ON cp.commit_id = a.id
        JOIN sysml2.commit parent    ON parent.id = cp.parent_commit_id
        WHERE NOT a.at_checkpoint
    ),
    walk (step, identity_id, version_id, checkpoint_derived_id, live_count) AS (
        SELECT 0, p_from, NULL::uuid, NULL::uuid, 0
        WHERE EXISTS (SELECT 1 FROM ancestry)

        UNION ALL

        SELECT w.step + 1,
               candidate.identity_id,
               CASE WHEN latest.version_id IS NULL THEN checkpointed.version_id
                    WHEN NOT latest.tombstone THEN latest.version_id
               END,
               checkpointed.derived_id,
               w.live_count + CASE WHEN COALESCE(NOT latest.tombstone, checkpointed.version_id IS NOT NULL) THEN 1 ELSE 0 END
        FROM walk w
        CROSS JOIN LATERAL (
            SELECT CASE
                WHEN p_class_kinds IS NULL AND p_descending THEN
                    (SELECT ev.identity_id
                     FROM sysml2.element_version ev
                     WHERE ev.project_id = p_project_id
                       AND ev.identity_id <= COALESCE(w.identity_id, 'ffffffff-ffff-ffff-ffff-ffffffffffff')
                       AND ev.identity_id IS DISTINCT FROM w.identity_id
                     ORDER BY ev.identity_id DESC
                     LIMIT 1)
                WHEN p_class_kinds IS NULL THEN
                    (SELECT ev.identity_id
                     FROM sysml2.element_version ev
                     WHERE ev.project_id = p_project_id
                       AND ev.identity_id >= COALESCE(w.identity_id, '00000000-0000-0000-0000-000000000000')
                       AND ev.identity_id IS DISTINCT FROM w.identity_id
                     ORDER BY ev.identity_id
                     LIMIT 1)
                WHEN p_descending THEN
                    (SELECT of_kind.id
                     FROM unnest(p_class_kinds) AS kind (class_kind)
                     CROSS JOIN LATERAL (
                         SELECT di.id
                         FROM sysml2.data_identity di
                         WHERE di.project_id = p_project_id
                           AND di.class_kind = kind.class_kind
                           AND di.id <= COALESCE(w.identity_id, 'ffffffff-ffff-ffff-ffff-ffffffffffff')
                           AND di.id IS DISTINCT FROM w.identity_id
                         ORDER BY di.id DESC
                         LIMIT 1) of_kind
                     ORDER BY of_kind.id DESC
                     LIMIT 1)
                ELSE
                    (SELECT of_kind.id
                     FROM unnest(p_class_kinds) AS kind (class_kind)
                     CROSS JOIN LATERAL (
                         SELECT di.id
                         FROM sysml2.data_identity di
                         WHERE di.project_id = p_project_id
                           AND di.class_kind = kind.class_kind
                           AND di.id >= COALESCE(w.identity_id, '00000000-0000-0000-0000-000000000000')
                           AND di.id IS DISTINCT FROM w.identity_id
                         ORDER BY di.id
                         LIMIT 1) of_kind
                     ORDER BY of_kind.id
                     LIMIT 1)
            END AS identity_id
            -- OFFSET 0 keeps the candidate a single subplan; pulled up, it runs once per reference
            OFFSET 0) candidate
        LEFT JOIN LATERAL (
            SELECT ev.version_id, ev.tombstone
            FROM ancestry a
            JOIN sysml2.element_version ev
              ON ev.project_id = p_project_id AND ev.commit_id = a.id AND ev.identity_id = candidate.identity_id
            ORDER BY a.created DESC, a.id DESC
            LIMIT 1) latest ON true
        LEFT JOIN sysml2.commit_checkpoint checkpointed
          ON checkpointed.project_id = p_project_id
         AND checkpointed.commit_id = (SELECT a.id FROM ancestry a WHERE a.at_checkpoint
                                       ORDER BY a.created DESC, a.id DESC LIMIT 1)
         AND checkpointed.identity_id = candidate.identity_id
        WHERE candidate.identity_id IS NOT NULL
          AND w.live_count < p_limit
    )
    SELECT w.identity_id,
           w.version_id,
           COALESCE((SELECT dv.derived_id
                     FROM ancestry a
                     JOIN sysml2.derived_version dv
                       ON dv.project_id = p_project_id AND dv.commit_id = a.id AND dv.identity_id = w.identity_id
                     ORDER BY a.created DESC, a.id DESC
                     LIMIT 1),
                    w.checkpoint_derived_id) AS derived_id
    FROM walk w
    WHERE w.version_id IS NOT NULL
    ORDER BY w.step;
$$;
