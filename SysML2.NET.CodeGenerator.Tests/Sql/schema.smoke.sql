-- Smoke test for SysML2.NET.CodeGenerator.Tests/Sql/schema.golden.sql
--
-- Scenario, exercising the load-bearing claim of the design:
--
--   c1: create Package "Old" and a PartUsage "wheel" owned by it.
--   c2: RENAME the package to "New". The PartUsage is NOT touched — no new element_version row
--       for it — yet its derived qualifiedName MUST change from Old::wheel to New::wheel.
--       This is the case that proves derived state cannot live on element_version.
--   c3: delete the PartUsage (tombstone).
--
-- Everything below runs on a clean database and RAISE EXCEPTIONs on any wrong answer.

SET search_path = sysml2, public;

INSERT INTO sysml2.model_version (id, name, source_fingerprint, kerml_version, sysml_version, release_tag) VALUES
    (1, 'smoke-release-1', 'smoke:v1', '1.0', '2.0', 'smoke-1'),
    (2, 'smoke-release-2', 'smoke:v2', '1.0', '2.0', 'smoke-2')
ON CONFLICT (id) DO NOTHING;

-- The FROZEN registry ids of the three metaclasses and three API data records this test uses
-- (see ClassKindRegistry) — identical to the generated schema's seeds, so this INSERT is a no-op
-- there and every hard-coded id in validate_references_at_commit() means the same thing in both
-- contexts.
INSERT INTO sysml2.class_kind (id, name, is_abstract, introduced_in) VALUES
    (116, 'OwningMembership', false, 1),
    (117, 'Package',          false, 1),
    (120, 'PartUsage',        false, 1),
    (1001, 'ExternalData',         false, 1),
    (1002, 'ExternalRelationship', false, 1),
    (1003, 'ProjectUsage',         false, 1)
ON CONFLICT (id) DO NOTHING;

INSERT INTO sysml2.project (id, name, created) VALUES
    ('11111111-0000-0000-0000-000000000000', 'SmokeProject', '2026-01-01T00:00:00Z');

INSERT INTO sysml2.commit (id, project_id, created, description, model_version_id) VALUES
    ('c1111111-0000-0000-0000-000000000000', '11111111-0000-0000-0000-000000000000', '2026-01-01T10:00:00Z', 'create', 1),
    ('c2222222-0000-0000-0000-000000000000', '11111111-0000-0000-0000-000000000000', '2026-01-01T11:00:00Z', 'rename package', 1),
    ('c3333333-0000-0000-0000-000000000000', '11111111-0000-0000-0000-000000000000', '2026-01-01T12:00:00Z', 'delete wheel', 1);

INSERT INTO sysml2.commit_parent (commit_id, parent_commit_id, ordinal) VALUES
    ('c2222222-0000-0000-0000-000000000000', 'c1111111-0000-0000-0000-000000000000', 0),
    ('c3333333-0000-0000-0000-000000000000', 'c2222222-0000-0000-0000-000000000000', 0);

INSERT INTO sysml2.branch (id, project_id, name, head_commit_id) VALUES
    ('b1111111-0000-0000-0000-000000000000', '11111111-0000-0000-0000-000000000000', 'main',
     'c2222222-0000-0000-0000-000000000000');

UPDATE sysml2.project SET default_branch_id = 'b1111111-0000-0000-0000-000000000000';

-- Identities: the stable @id of each element, independent of version — TYPED (§4): the
-- metaclass is invariant across versions, so it lives on the identity.
INSERT INTO sysml2.data_identity (id, project_id, class_kind) VALUES
    ('e1111111-0000-0000-0000-000000000000', '11111111-0000-0000-0000-000000000000',
     (SELECT id FROM sysml2.class_kind WHERE name = 'Package')),
    ('e2222222-0000-0000-0000-000000000000', '11111111-0000-0000-0000-000000000000',
     (SELECT id FROM sysml2.class_kind WHERE name = 'PartUsage'));

----------------------------------------------------------------------------------------------
-- c1 — create both elements
----------------------------------------------------------------------------------------------

INSERT INTO sysml2.element_version
    (project_id, version_id, identity_id, commit_id, class_kind, tombstone,
     element_id, declared_name, is_implied_included, stored_json)
VALUES
    ('11111111-0000-0000-0000-000000000000', 'a1111111-0000-0000-0000-000000000000',
     'e1111111-0000-0000-0000-000000000000', 'c1111111-0000-0000-0000-000000000000', (SELECT id FROM sysml2.class_kind WHERE name = 'Package'), false,
     'e1111111-0000-0000-0000-000000000000', 'Old', false,
     '{"@id":"e1111111-0000-0000-0000-000000000000","@type":"Package","declaredName":"Old"}'),

    ('11111111-0000-0000-0000-000000000000', 'a2222222-0000-0000-0000-000000000000',
     'e2222222-0000-0000-0000-000000000000', 'c1111111-0000-0000-0000-000000000000', (SELECT id FROM sysml2.class_kind WHERE name = 'PartUsage'), false,
     'e2222222-0000-0000-0000-000000000000', 'wheel', false,
     '{"@id":"e2222222-0000-0000-0000-000000000000","@type":"PartUsage","declaredName":"wheel"}');

-- PartUsage participates in type_version / feature_version / usage_version / occurrence_usage_version
INSERT INTO sysml2.type_version    VALUES ('11111111-0000-0000-0000-000000000000', 'a2222222-0000-0000-0000-000000000000',
                                     (SELECT id FROM sysml2.class_kind WHERE name = 'PartUsage'), false, false);
INSERT INTO sysml2.feature_version VALUES ('11111111-0000-0000-0000-000000000000', 'a2222222-0000-0000-0000-000000000000',
                                     (SELECT id FROM sysml2.class_kind WHERE name = 'PartUsage'),
                                     NULL, false, false, false, false, false, false, true, NULL);
INSERT INTO sysml2.usage_version   VALUES ('11111111-0000-0000-0000-000000000000', 'a2222222-0000-0000-0000-000000000000',
                                     (SELECT id FROM sysml2.class_kind WHERE name = 'PartUsage'), false);
INSERT INTO sysml2.occurrence_usage_version VALUES ('11111111-0000-0000-0000-000000000000', 'a2222222-0000-0000-0000-000000000000',
                                     (SELECT id FROM sysml2.class_kind WHERE name = 'PartUsage'), false, NULL);

INSERT INTO sysml2.derived_version
    (project_id, derived_id, identity_id, commit_id, owner, qualified_name, name, derived_json)
VALUES
    ('11111111-0000-0000-0000-000000000000', 'd1111111-0000-0000-0000-000000000000',
     'e1111111-0000-0000-0000-000000000000', 'c1111111-0000-0000-0000-000000000000',
     NULL, 'Old', 'Old', '{"qualifiedName":"Old","name":"Old","owner":null}'),

    ('11111111-0000-0000-0000-000000000000', 'd2222222-0000-0000-0000-000000000000',
     'e2222222-0000-0000-0000-000000000000', 'c1111111-0000-0000-0000-000000000000',
     'e1111111-0000-0000-0000-000000000000', 'Old::wheel', 'wheel',
     '{"qualifiedName":"Old::wheel","name":"wheel","owner":"e1111111-0000-0000-0000-000000000000"}');

----------------------------------------------------------------------------------------------
-- c2 — rename the Package ONLY. No new element_version row for the PartUsage.
--      But the PartUsage DOES get a new derived_version row: it is in the impact radius.
----------------------------------------------------------------------------------------------

INSERT INTO sysml2.element_version
    (project_id, version_id, identity_id, commit_id, class_kind, tombstone,
     element_id, declared_name, is_implied_included, stored_json)
VALUES
    ('11111111-0000-0000-0000-000000000000', 'a3333333-0000-0000-0000-000000000000',
     'e1111111-0000-0000-0000-000000000000', 'c2222222-0000-0000-0000-000000000000', (SELECT id FROM sysml2.class_kind WHERE name = 'Package'), false,
     'e1111111-0000-0000-0000-000000000000', 'New', false,
     '{"@id":"e1111111-0000-0000-0000-000000000000","@type":"Package","declaredName":"New"}');

INSERT INTO sysml2.derived_version
    (project_id, derived_id, identity_id, commit_id, owner, qualified_name, name, derived_json)
VALUES
    ('11111111-0000-0000-0000-000000000000', 'd3333333-0000-0000-0000-000000000000',
     'e1111111-0000-0000-0000-000000000000', 'c2222222-0000-0000-0000-000000000000',
     NULL, 'New', 'New', '{"qualifiedName":"New","name":"New","owner":null}'),

    -- the impact radius: the child's derived values changed although the child did not
    ('11111111-0000-0000-0000-000000000000', 'd4444444-0000-0000-0000-000000000000',
     'e2222222-0000-0000-0000-000000000000', 'c2222222-0000-0000-0000-000000000000',
     'e1111111-0000-0000-0000-000000000000', 'New::wheel', 'wheel',
     '{"qualifiedName":"New::wheel","name":"wheel","owner":"e1111111-0000-0000-0000-000000000000"}');

INSERT INTO sysml2.branch_head (project_id, branch_id, identity_id, version_id, derived_id) VALUES
    ('11111111-0000-0000-0000-000000000000', 'b1111111-0000-0000-0000-000000000000',
     'e1111111-0000-0000-0000-000000000000', 'a3333333-0000-0000-0000-000000000000', 'd3333333-0000-0000-0000-000000000000'),
    ('11111111-0000-0000-0000-000000000000', 'b1111111-0000-0000-0000-000000000000',
     'e2222222-0000-0000-0000-000000000000', 'a2222222-0000-0000-0000-000000000000', 'd4444444-0000-0000-0000-000000000000');

----------------------------------------------------------------------------------------------
-- c3 — delete the PartUsage (DataVersion.payload = null)
----------------------------------------------------------------------------------------------

INSERT INTO sysml2.element_version
    (project_id, version_id, identity_id, commit_id, class_kind, tombstone)
VALUES
    ('11111111-0000-0000-0000-000000000000', 'a4444444-0000-0000-0000-000000000000',
     'e2222222-0000-0000-0000-000000000000', 'c3333333-0000-0000-0000-000000000000', (SELECT id FROM sysml2.class_kind WHERE name = 'PartUsage'), true);

----------------------------------------------------------------------------------------------
-- ASSERTIONS
----------------------------------------------------------------------------------------------

DO $$
DECLARE
    proj      constant uuid := '11111111-0000-0000-0000-000000000000';
    wheel     constant uuid := 'e2222222-0000-0000-0000-000000000000';
    c1        constant uuid := 'c1111111-0000-0000-0000-000000000000';
    c2        constant uuid := 'c2222222-0000-0000-0000-000000000000';
    c3        constant uuid := 'c3333333-0000-0000-0000-000000000000';
    actual    text;
    actual_id uuid;
    row_count int;
BEGIN
    -- 1. At c1 the wheel's qualifiedName is Old::wheel
    SELECT dv.qualified_name INTO actual
    FROM sysml2.resolve_commit_state(proj, c1) r
    JOIN sysml2.derived_version dv ON dv.project_id = proj AND dv.derived_id = r.derived_id
    WHERE r.identity_id = wheel;

    IF actual IS DISTINCT FROM 'Old::wheel' THEN
        RAISE EXCEPTION 'FAIL 1: qualifiedName at c1 = %, expected Old::wheel', actual;
    END IF;
    RAISE NOTICE 'PASS 1: qualifiedName at c1 = Old::wheel';

    -- 2. At c2 the qualifiedName is New::wheel -- WITHOUT the wheel having a new version
    SELECT dv.qualified_name, r.version_id INTO actual, actual_id
    FROM sysml2.resolve_commit_state(proj, c2) r
    JOIN sysml2.derived_version dv ON dv.project_id = proj AND dv.derived_id = r.derived_id
    WHERE r.identity_id = wheel;

    IF actual IS DISTINCT FROM 'New::wheel' THEN
        RAISE EXCEPTION 'FAIL 2a: qualifiedName at c2 = %, expected New::wheel', actual;
    END IF;
    RAISE NOTICE 'PASS 2a: qualifiedName at c2 = New::wheel (derived changed)';

    IF actual_id IS DISTINCT FROM 'a2222222-0000-0000-0000-000000000000'::uuid THEN
        RAISE EXCEPTION 'FAIL 2b: wheel version at c2 = %, expected the ORIGINAL a2222222 (unchanged)', actual_id;
    END IF;
    RAISE NOTICE 'PASS 2b: wheel still resolves to its ORIGINAL version a2222222 (stored unchanged)';

    -- 3. At c3 the wheel is gone (tombstone), and only the Package survives
    SELECT count(*) INTO row_count
    FROM sysml2.resolve_commit_state(proj, c3) r
    WHERE r.identity_id = wheel;

    IF row_count <> 0 THEN
        RAISE EXCEPTION 'FAIL 3a: wheel still present at c3 (tombstone not honoured)';
    END IF;

    SELECT count(*) INTO row_count FROM sysml2.resolve_commit_state(proj, c3);
    IF row_count <> 1 THEN
        RAISE EXCEPTION 'FAIL 3b: expected 1 surviving element at c3, got %', row_count;
    END IF;
    RAISE NOTICE 'PASS 3: wheel tombstoned at c3; 1 element survives';

    -- 4. Branch-head read path returns stored || derived as one merged payload
    SELECT sysml2.get_element_at_branch_head('b1111111-0000-0000-0000-000000000000', wheel) ->> 'qualifiedName'
    INTO actual;

    IF actual IS DISTINCT FROM 'New::wheel' THEN
        RAISE EXCEPTION 'FAIL 4a: branch-head payload qualifiedName = %, expected New::wheel', actual;
    END IF;

    SELECT sysml2.get_element_at_branch_head('b1111111-0000-0000-0000-000000000000', wheel) ->> '@type'
    INTO actual;

    IF actual IS DISTINCT FROM 'PartUsage' THEN
        RAISE EXCEPTION 'FAIL 4b: branch-head payload @type = %, expected PartUsage', actual;
    END IF;
    RAISE NOTICE 'PASS 4: branch-head read merges stored_json (@type) with derived_json (qualifiedName)';

    -- 5. get_elements_at_commit returns merged payloads for the whole snapshot
    SELECT count(*) INTO row_count FROM sysml2.get_elements_at_commit(proj, c2);
    IF row_count <> 2 THEN
        RAISE EXCEPTION 'FAIL 5: expected 2 elements at c2, got %', row_count;
    END IF;
    RAISE NOTICE 'PASS 5: get_elements_at_commit(c2) returns 2 merged payloads';
END;
$$;

-- 6. The monotonic-commit trigger must reject a parent edge that goes backwards in time.
--    The snapshot resolver orders by commit.created, so a violation would silently produce the
--    WRONG snapshot rather than an error. Prove the trigger fires.
DO $$
BEGIN
    INSERT INTO sysml2.commit (id, project_id, created, model_version_id)
    VALUES ('c9999999-0000-0000-0000-000000000000', '11111111-0000-0000-0000-000000000000',
            '2020-01-01T00:00:00Z', 1);   -- older than its parent-to-be

    BEGIN
        INSERT INTO sysml2.commit_parent (commit_id, parent_commit_id, ordinal)
        VALUES ('c9999999-0000-0000-0000-000000000000', 'c1111111-0000-0000-0000-000000000000', 0);

        RAISE EXCEPTION 'FAIL 6: non-monotonic commit parent was ACCEPTED';
    EXCEPTION WHEN check_violation THEN
        RAISE NOTICE 'PASS 6: non-monotonic commit parent rejected by trg_commit_parent_monotonic';
    END;
END;
$$;

-- 7. Referential integrity targets IDENTITIES, not versions: a reference to an unknown element
--    must be rejected.
DO $$
BEGIN
    BEGIN
        INSERT INTO sysml2.element_owned_relationship (project_id, version_id, ordinal, target_identity)
        VALUES ('11111111-0000-0000-0000-000000000000', 'a1111111-0000-0000-0000-000000000000', 0,
                'dddddddd-dead-dead-dead-dddddddddddd');

        RAISE EXCEPTION 'FAIL 7: dangling reference to a non-existent data_identity was ACCEPTED';
    EXCEPTION WHEN foreign_key_violation THEN
        RAISE NOTICE 'PASS 7: dangling element reference rejected by FK to data_identity';
    END;
END;
$$;

----------------------------------------------------------------------------------------------
-- MERGE SCENARIO — the DAG fold's hardest case.
--
--   c1 ──> c2 (rename Package to "New") ──> c3 (delete wheel)
--    \                                  \
--     \                                  ──> c5 (MERGE: parents c2 + c4,
--      ──> c4 (rename Package to "Other")        resolves Package to "Merged")
--
-- Clause 7.1.2: "A Commit must resolve all conflicts in its parent Commits" — the merge carries
-- the resolution in its OWN change set, which is exactly why newest-ancestor-wins is correct.
-- Note c3 is NOT an ancestor of c5, so the wheel deleted at c3 must still be ALIVE at c5.
----------------------------------------------------------------------------------------------

INSERT INTO sysml2.commit (id, project_id, created, description, model_version_id) VALUES
    ('c4444444-0000-0000-0000-000000000000', '11111111-0000-0000-0000-000000000000', '2026-01-01T10:30:00Z', 'concurrent rename on side branch', 1),
    ('c5555555-0000-0000-0000-000000000000', '11111111-0000-0000-0000-000000000000', '2026-01-01T13:00:00Z', 'merge c2 + c4', 1);

INSERT INTO sysml2.commit_parent (commit_id, parent_commit_id, ordinal) VALUES
    ('c4444444-0000-0000-0000-000000000000', 'c1111111-0000-0000-0000-000000000000', 0),
    ('c5555555-0000-0000-0000-000000000000', 'c2222222-0000-0000-0000-000000000000', 0),
    ('c5555555-0000-0000-0000-000000000000', 'c4444444-0000-0000-0000-000000000000', 1);

INSERT INTO sysml2.element_version
    (project_id, version_id, identity_id, commit_id, class_kind, tombstone,
     element_id, declared_name, is_implied_included, stored_json)
VALUES
    -- c4: the side branch renames the Package to "Other" (conflicts with c2's "New")
    ('11111111-0000-0000-0000-000000000000', 'a5555555-0000-0000-0000-000000000000',
     'e1111111-0000-0000-0000-000000000000', 'c4444444-0000-0000-0000-000000000000', (SELECT id FROM sysml2.class_kind WHERE name = 'Package'), false,
     'e1111111-0000-0000-0000-000000000000', 'Other', false,
     '{"@id":"e1111111-0000-0000-0000-000000000000","@type":"Package","declaredName":"Other"}'),

    -- c5: the merge resolves the conflict to "Merged" in its own change set
    ('11111111-0000-0000-0000-000000000000', 'a6666666-0000-0000-0000-000000000000',
     'e1111111-0000-0000-0000-000000000000', 'c5555555-0000-0000-0000-000000000000', (SELECT id FROM sysml2.class_kind WHERE name = 'Package'), false,
     'e1111111-0000-0000-0000-000000000000', 'Merged', false,
     '{"@id":"e1111111-0000-0000-0000-000000000000","@type":"Package","declaredName":"Merged"}');

DO $$
DECLARE
    proj      constant uuid := '11111111-0000-0000-0000-000000000000';
    package   constant uuid := 'e1111111-0000-0000-0000-000000000000';
    wheel     constant uuid := 'e2222222-0000-0000-0000-000000000000';
    c5        constant uuid := 'c5555555-0000-0000-0000-000000000000';
    actual    text;
    actual_id uuid;
    row_count int;
BEGIN
    -- 8a. At the merge, the Package resolves to the MERGE's own resolution, not either parent's
    SELECT ev.declared_name, r.version_id INTO actual, actual_id
    FROM sysml2.resolve_commit_state(proj, c5) r
    JOIN sysml2.element_version ev ON ev.project_id = proj AND ev.version_id = r.version_id
    WHERE r.identity_id = package;

    IF actual IS DISTINCT FROM 'Merged'
       OR actual_id IS DISTINCT FROM 'a6666666-0000-0000-0000-000000000000'::uuid THEN
        RAISE EXCEPTION 'FAIL 8a: Package at merge = % (version %), expected Merged (a6666666)', actual, actual_id;
    END IF;
    RAISE NOTICE 'PASS 8a: merge resolution wins over both parents (Package = Merged)';

    -- 8b. The wheel was deleted on c3, but c3 is NOT an ancestor of the merge — it must be
    --     alive at c5, still at its original version from c1.
    SELECT r.version_id INTO actual_id
    FROM sysml2.resolve_commit_state(proj, c5) r
    WHERE r.identity_id = wheel;

    IF actual_id IS DISTINCT FROM 'a2222222-0000-0000-0000-000000000000'::uuid THEN
        RAISE EXCEPTION 'FAIL 8b: wheel at merge = %, expected original a2222222 (c3 is not an ancestor)', actual_id;
    END IF;
    RAISE NOTICE 'PASS 8b: wheel alive at merge (deletion on c3 correctly out of scope)';

    -- 8c. Exactly 2 elements at the merge; and the wheel still carries its newest derived row
    --     (d4444444, written at c2 — reachable through the c2 parent).
    SELECT count(*) INTO row_count FROM sysml2.resolve_commit_state(proj, c5);
    IF row_count <> 2 THEN
        RAISE EXCEPTION 'FAIL 8c: expected 2 elements at merge, got %', row_count;
    END IF;

    SELECT r.derived_id INTO actual_id
    FROM sysml2.resolve_commit_state(proj, c5) r
    WHERE r.identity_id = wheel;

    IF actual_id IS DISTINCT FROM 'd4444444-0000-0000-0000-000000000000'::uuid THEN
        RAISE EXCEPTION 'FAIL 8c: wheel derived at merge = %, expected d4444444 (from c2 side)', actual_id;
    END IF;
    RAISE NOTICE 'PASS 8c: merge snapshot complete; derived state folds across the DAG';
END;
$$;
----------------------------------------------------------------------------------------------
-- OVERLAY SCENARIO — branch_head as sparse divergence over a base checkpoint.
--
-- Checkpoint c2, fork branch b2 from it with ZERO overlay rows, then diverge by deleting the
-- wheel on b2 only. Reads must merge overlay-over-checkpoint; branch deletion must remove only
-- the overlay.
----------------------------------------------------------------------------------------------

DO $$
DECLARE
    proj      constant uuid := '11111111-0000-0000-0000-000000000000';
    c2        constant uuid := 'c2222222-0000-0000-0000-000000000000';
    b2        constant uuid := 'b2222222-0000-0000-0000-000000000000';
    wheel     constant uuid := 'e2222222-0000-0000-0000-000000000000';
    row_count bigint;
    actual    text;
BEGIN
    row_count := sysml2.build_commit_checkpoint(proj, c2);

    IF row_count <> 2 THEN
        RAISE EXCEPTION 'FAIL 9a: checkpoint at c2 materialized % rows, expected 2', row_count;
    END IF;
    RAISE NOTICE 'PASS 9a: build_commit_checkpoint(c2) materialized 2 rows';

    INSERT INTO sysml2.branch (id, project_id, name, head_commit_id, base_commit_id)
    VALUES (b2, proj, 'overlay-branch', c2, c2);

    -- zero overlay rows written: branch creation is O(1), reads come from the checkpoint
    SELECT sysml2.get_element_at_branch_head(b2, wheel) ->> 'qualifiedName' INTO actual;

    IF actual IS DISTINCT FROM 'New::wheel' THEN
        RAISE EXCEPTION 'FAIL 9b: empty-overlay read = %, expected New::wheel from the base checkpoint', actual;
    END IF;
    RAISE NOTICE 'PASS 9b: empty overlay reads through to the base checkpoint';

    SELECT count(*) INTO row_count FROM sysml2.get_elements_at_branch_head(b2);

    IF row_count <> 2 THEN
        RAISE EXCEPTION 'FAIL 9c: set read over empty overlay returned %, expected 2', row_count;
    END IF;
    RAISE NOTICE 'PASS 9c: set read over empty overlay returns the full checkpoint state';

    -- diverge: delete the wheel ON THIS BRANCH ONLY (tombstone overlay row pointing at the
    -- tombstone element_version written at c3)
    INSERT INTO sysml2.branch_head (project_id, branch_id, identity_id, version_id, derived_id, is_tombstone)
    VALUES (proj, b2, wheel, 'a4444444-0000-0000-0000-000000000000', NULL, true);

    IF sysml2.get_element_at_branch_head(b2, wheel) IS NOT NULL THEN
        RAISE EXCEPTION 'FAIL 9d: tombstoned overlay row did not mask the checkpoint';
    END IF;
    RAISE NOTICE 'PASS 9d: overlay tombstone masks the checkpoint row';

    SELECT count(*) INTO row_count FROM sysml2.get_elements_at_branch_head(b2);

    IF row_count <> 1 THEN
        RAISE EXCEPTION 'FAIL 9e: set read after overlay tombstone returned %, expected 1', row_count;
    END IF;
    RAISE NOTICE 'PASS 9e: set read merges overlay divergence over the checkpoint';

    -- branch deletion removes ONLY the overlay; the shared checkpoint stays
    DELETE FROM sysml2.branch WHERE id = b2;

    SELECT count(*) INTO row_count FROM sysml2.branch_head bh WHERE bh.project_id = proj AND bh.branch_id = b2;

    IF row_count <> 0 THEN
        RAISE EXCEPTION 'FAIL 9f: branch deletion left % overlay rows behind', row_count;
    END IF;

    SELECT count(*) INTO row_count FROM sysml2.commit_checkpoint cc WHERE cc.project_id = proj AND cc.commit_id = c2;

    IF row_count <> 2 THEN
        RAISE EXCEPTION 'FAIL 9f: branch deletion damaged the shared checkpoint (% rows left)', row_count;
    END IF;
    RAISE NOTICE 'PASS 9f: branch deletion removed only the overlay; shared checkpoint intact';
END;
$$;

----------------------------------------------------------------------------------------------
-- DETERMINISM SCENARIO — sibling commits sharing a timestamp.
--
-- The monotonicity invariant orders parent edges only; siblings c6/c7 legitimately share
-- created. A merge that (illegally) fails to restate the conflict must still resolve
-- DETERMINISTICALLY: the id DESC tiebreaker picks c7 (greater id) on every run.
----------------------------------------------------------------------------------------------

INSERT INTO sysml2.commit (id, project_id, created, description, model_version_id) VALUES
    ('c6666666-0000-0000-0000-000000000000', '11111111-0000-0000-0000-000000000000', '2026-01-01T11:30:00Z', 'sibling A', 1),
    ('c7777777-0000-0000-0000-000000000000', '11111111-0000-0000-0000-000000000000', '2026-01-01T11:30:00Z', 'sibling B', 1),
    ('c8888888-0000-0000-0000-000000000000', '11111111-0000-0000-0000-000000000000', '2026-01-01T14:00:00Z', 'merge without restating', 1);

INSERT INTO sysml2.commit_parent (commit_id, parent_commit_id, ordinal) VALUES
    ('c6666666-0000-0000-0000-000000000000', 'c1111111-0000-0000-0000-000000000000', 0),
    ('c7777777-0000-0000-0000-000000000000', 'c1111111-0000-0000-0000-000000000000', 0),
    ('c8888888-0000-0000-0000-000000000000', 'c6666666-0000-0000-0000-000000000000', 0),
    ('c8888888-0000-0000-0000-000000000000', 'c7777777-0000-0000-0000-000000000000', 1);

INSERT INTO sysml2.element_version
    (project_id, version_id, identity_id, commit_id, class_kind, tombstone,
     element_id, declared_name, is_implied_included, stored_json)
VALUES
    ('11111111-0000-0000-0000-000000000000', 'a7777777-0000-0000-0000-000000000000',
     'e1111111-0000-0000-0000-000000000000', 'c6666666-0000-0000-0000-000000000000', (SELECT id FROM sysml2.class_kind WHERE name = 'Package'), false,
     'e1111111-0000-0000-0000-000000000000', 'SiblingA', false,
     '{"@id":"e1111111-0000-0000-0000-000000000000","@type":"Package","declaredName":"SiblingA"}'),

    ('11111111-0000-0000-0000-000000000000', 'a8888888-0000-0000-0000-000000000000',
     'e1111111-0000-0000-0000-000000000000', 'c7777777-0000-0000-0000-000000000000', (SELECT id FROM sysml2.class_kind WHERE name = 'Package'), false,
     'e1111111-0000-0000-0000-000000000000', 'SiblingB', false,
     '{"@id":"e1111111-0000-0000-0000-000000000000","@type":"Package","declaredName":"SiblingB"}');

DO $$
DECLARE
    proj      constant uuid := '11111111-0000-0000-0000-000000000000';
    package   constant uuid := 'e1111111-0000-0000-0000-000000000000';
    c8        constant uuid := 'c8888888-0000-0000-0000-000000000000';
    first_id  uuid;
    second_id uuid;
BEGIN
    SELECT r.version_id INTO first_id
    FROM sysml2.resolve_commit_state(proj, c8) r
    WHERE r.identity_id = package;

    SELECT r.version_id INTO second_id
    FROM sysml2.resolve_commit_state(proj, c8) r
    WHERE r.identity_id = package;

    IF first_id IS DISTINCT FROM 'a8888888-0000-0000-0000-000000000000'::uuid
       OR second_id IS DISTINCT FROM first_id THEN
        RAISE EXCEPTION 'FAIL 10a: timestamp tie resolved to % then % — expected a8888888 (c7, greater id) both times', first_id, second_id;
    END IF;
    RAISE NOTICE 'PASS 10a: sibling-timestamp tie resolves deterministically (id DESC winner)';

    SELECT r.version_id INTO first_id
    FROM sysml2.resolve_element_at_commit(proj, c8, package) r;

    IF first_id IS DISTINCT FROM 'a8888888-0000-0000-0000-000000000000'::uuid THEN
        RAISE EXCEPTION 'FAIL 10b: resolve_element_at_commit tie winner = %, expected a8888888', first_id;
    END IF;
    RAISE NOTICE 'PASS 10b: single-element resolver agrees with the full fold on the tie';
END;
$$;

----------------------------------------------------------------------------------------------
-- MULTI-VERSION SCENARIO — commit-stamped metamodel releases.
--
-- The registry seeds are idempotent; a CONVERSION COMMIT (single parent, higher release) is
-- the only way up; downgrades and mixed-release merges must be rejected by
-- trg_commit_parent_version rather than silently mixing payload shapes.
----------------------------------------------------------------------------------------------

DO $$
DECLARE
    proj        constant uuid := '11111111-0000-0000-0000-000000000000';
    c2          constant uuid := 'c2222222-0000-0000-0000-000000000000';
    c3          constant uuid := 'c3333333-0000-0000-0000-000000000000';
    c4          constant uuid := 'c4444444-0000-0000-0000-000000000000';
    conv        constant uuid := 'ca111111-0000-0000-0000-000000000000';   -- conversion commit, release 2
    down        constant uuid := 'ca222222-0000-0000-0000-000000000000';   -- downgrade attempt, release 1
    mixed       constant uuid := 'ca333333-0000-0000-0000-000000000000';   -- mixed-release merge attempt
    combo       constant uuid := 'ca444444-0000-0000-0000-000000000000';   -- convert+merge combo attempt
    count_before int;
    count_after  int;
BEGIN
    -- 11a. The registry seeds are idempotent: re-applying them to a populated database is a
    --      no-op, not a corruption (the old FRESH-INSTALLS-ONLY trap is gone by construction).
    SELECT count(*) INTO count_before FROM sysml2.class_kind;

    INSERT INTO sysml2.class_kind (id, name, is_abstract, introduced_in) VALUES
        (116, 'OwningMembership', false, 1),
        (117, 'Package',          false, 1),
        (120, 'PartUsage',        false, 1)
    ON CONFLICT (id) DO NOTHING;

    SELECT count(*) INTO count_after FROM sysml2.class_kind;

    IF count_after <> count_before THEN
        RAISE EXCEPTION 'FAIL 11a: seed re-apply changed class_kind from % to % rows', count_before, count_after;
    END IF;
    RAISE NOTICE 'PASS 11a: class_kind seed re-apply is idempotent';

    -- 11b. A conversion commit — single parent, HIGHER release — is accepted.
    INSERT INTO sysml2.commit (id, project_id, created, description, model_version_id)
    VALUES (conv, proj, '2026-01-01T15:00:00Z', 'conversion to release 2', 2);

    INSERT INTO sysml2.commit_parent (commit_id, parent_commit_id, ordinal)
    VALUES (conv, c3, 0);

    RAISE NOTICE 'PASS 11b: conversion commit (release 1 -> 2, single parent) accepted';

    -- 11c. A DOWNGRADE — child in an older release than its parent — is rejected.
    INSERT INTO sysml2.commit (id, project_id, created, description, model_version_id)
    VALUES (down, proj, '2026-01-01T15:30:00Z', 'illegal downgrade', 1);

    BEGIN
        INSERT INTO sysml2.commit_parent (commit_id, parent_commit_id, ordinal)
        VALUES (down, conv, 0);

        RAISE EXCEPTION 'FAIL 11c: downgrade commit parent was ACCEPTED';
    EXCEPTION WHEN check_violation THEN
        RAISE NOTICE 'PASS 11c: downgrade rejected by trg_commit_parent_version';
    END;

    -- 11d. A MERGE across releases — parents 2 and 1 — is rejected the moment the second
    --      parent edge lands, regardless of insertion order.
    INSERT INTO sysml2.commit (id, project_id, created, description, model_version_id)
    VALUES (mixed, proj, '2026-01-01T16:00:00Z', 'illegal mixed-release merge', 2);

    BEGIN
        INSERT INTO sysml2.commit_parent (commit_id, parent_commit_id, ordinal)
        VALUES (mixed, conv, 0),
               (mixed, c2, 1);

        RAISE EXCEPTION 'FAIL 11d: mixed-release merge was ACCEPTED';
    EXCEPTION WHEN check_violation THEN
        RAISE NOTICE 'PASS 11d: mixed-release merge rejected (convert first, then merge)';
    END;

    -- 11e. A convert+merge COMBO — both parents in release 1, child claiming release 2 — is
    --      also rejected: the conversion must be its own single-parent commit.
    INSERT INTO sysml2.commit (id, project_id, created, description, model_version_id)
    VALUES (combo, proj, '2026-01-01T16:30:00Z', 'illegal convert+merge combo', 2);

    BEGIN
        INSERT INTO sysml2.commit_parent (commit_id, parent_commit_id, ordinal)
        VALUES (combo, c2, 0),
               (combo, c4, 1);

        RAISE EXCEPTION 'FAIL 11e: convert+merge combo was ACCEPTED';
    EXCEPTION WHEN check_violation THEN
        RAISE NOTICE 'PASS 11e: convert+merge combo rejected (conversion must be single-parent)';
    END;
END;
$$;

----------------------------------------------------------------------------------------------
-- TYPED-IDENTITY & REFERENCE-VALIDATION SCENARIO
--
-- The composite FK makes a version that claims a different metaclass than its identity
-- impossible; validate_references_at_commit() reports what FKs cannot: 'wrong-type' (via the
-- typed identity) and 'dangling' (target not alive in the commit's snapshot).
----------------------------------------------------------------------------------------------

DO $$
DECLARE
    proj      constant uuid := '11111111-0000-0000-0000-000000000000';
    e1        constant uuid := 'e1111111-0000-0000-0000-000000000000';
    e2        constant uuid := 'e2222222-0000-0000-0000-000000000000';
    c2        constant uuid := 'c2222222-0000-0000-0000-000000000000';
    c12       constant uuid := 'cb111111-0000-0000-0000-000000000000';   -- parentless probe commit
    e3        constant uuid := 'e3333333-0000-0000-0000-000000000000';   -- Package, refs e2 (wrong type)
    e4        constant uuid := 'e4444444-0000-0000-0000-000000000000';   -- Package, refs e5 (dangling)
    e5        constant uuid := 'e5555555-0000-0000-0000-000000000000';   -- OwningMembership, never given a version
    row_count int;
BEGIN
    INSERT INTO sysml2.commit (id, project_id, created, description, model_version_id)
    VALUES (c12, proj, '2026-01-01T17:00:00Z', 'reference-validation probe', 1);

    INSERT INTO sysml2.data_identity (id, project_id, class_kind) VALUES
        (e3, proj, (SELECT id FROM sysml2.class_kind WHERE name = 'Package')),
        (e4, proj, (SELECT id FROM sysml2.class_kind WHERE name = 'Package')),
        (e5, proj, (SELECT id FROM sysml2.class_kind WHERE name = 'OwningMembership'));

    -- 12a. The composite FK rejects a version claiming a different metaclass than its identity
    --      (e1 is a Package identity; the row claims PartUsage).
    BEGIN
        INSERT INTO sysml2.element_version
            (project_id, version_id, identity_id, commit_id, class_kind, tombstone,
             element_id, declared_name, is_implied_included, stored_json)
        VALUES
            (proj, 'ab111111-0000-0000-0000-000000000000', e1, c12,
             (SELECT id FROM sysml2.class_kind WHERE name = 'PartUsage'), false,
             'e1111111-0000-0000-0000-000000000000', 'Imposter', false, '{}');

        RAISE EXCEPTION 'FAIL 12a: version with a different class_kind than its identity was ACCEPTED';
    EXCEPTION WHEN foreign_key_violation THEN
        RAISE NOTICE 'PASS 12a: typed identity rejects a version whose class_kind contradicts its identity';
    END;

    -- 12b. The healthy snapshot at c2 validates clean.
    SELECT count(*) INTO row_count FROM sysml2.validate_references_at_commit(proj, c2);

    IF row_count <> 0 THEN
        RAISE EXCEPTION 'FAIL 12b: healthy snapshot reported % reference problems', row_count;
    END IF;
    RAISE NOTICE 'PASS 12b: healthy snapshot validates clean';

    -- 12c. A wrong-type reference (owning_relationship -> a PartUsage, not a Relationship) and
    --      a dangling reference (owning_relationship -> a Membership identity with no live
    --      version at c12) are both reported, and nothing else.
    INSERT INTO sysml2.element_version
        (project_id, version_id, identity_id, commit_id, class_kind, tombstone,
         element_id, declared_name, is_implied_included, owning_relationship, stored_json)
    VALUES
        (proj, 'ab222222-0000-0000-0000-000000000000', e3, c12,
         (SELECT id FROM sysml2.class_kind WHERE name = 'Package'), false,
         'e3333333-0000-0000-0000-000000000000', 'WrongTypedRef', false, e2, '{}'),

        (proj, 'ab333333-0000-0000-0000-000000000000', e4, c12,
         (SELECT id FROM sysml2.class_kind WHERE name = 'Package'), false,
         'e4444444-0000-0000-0000-000000000000', 'DanglingRef', false, e5, '{}');

    SELECT count(*) INTO row_count FROM sysml2.validate_references_at_commit(proj, c12);

    IF row_count <> 2 THEN
        RAISE EXCEPTION 'FAIL 12c: expected exactly 2 reference problems at c12, got %', row_count;
    END IF;

    SELECT count(*) INTO row_count
    FROM sysml2.validate_references_at_commit(proj, c12) validation
    WHERE (validation.source_identity = e3 AND validation.target_identity = e2 AND validation.problem = 'wrong-type')
       OR (validation.source_identity = e4 AND validation.target_identity = e5 AND validation.problem = 'dangling');

    IF row_count <> 2 THEN
        RAISE EXCEPTION 'FAIL 12c: the 2 problems are not the expected wrong-type/dangling pair';
    END IF;
    RAISE NOTICE 'PASS 12c: validate_references_at_commit reports wrong-type and dangling, nothing else';
END;
$$;

----------------------------------------------------------------------------------------------
-- INCREMENTAL-VALIDATION SCENARIO — the O(change set) tier.
--
--   c13 (parent c2): adds membership e7 and package e6 referencing it — a HEALTHY commit.
--   c14 (parent c13): tombstones e7 ONLY. The incremental tier must catch the reverse
--   direction: live, UNCHANGED e6 is left dangling — the case naive change-set validation
--   misses — and must agree with the full audit pass.
----------------------------------------------------------------------------------------------

DO $$
DECLARE
    proj      constant uuid := '11111111-0000-0000-0000-000000000000';
    c2        constant uuid := 'c2222222-0000-0000-0000-000000000000';
    c12       constant uuid := 'cb111111-0000-0000-0000-000000000000';
    c13       constant uuid := 'cc111111-0000-0000-0000-000000000000';
    c14       constant uuid := 'cd111111-0000-0000-0000-000000000000';
    e3        constant uuid := 'e3333333-0000-0000-0000-000000000000';
    e4        constant uuid := 'e4444444-0000-0000-0000-000000000000';
    e5        constant uuid := 'e5555555-0000-0000-0000-000000000000';
    e6        constant uuid := 'e6666666-0000-0000-0000-000000000000';   -- Package, refs e7
    e7        constant uuid := 'e7777777-0000-0000-0000-000000000000';   -- OwningMembership, tombstoned at c14
    row_count int;
BEGIN
    -- 13a. The incremental tier reports c12's own outgoing problems — and exactly those.
    SELECT count(*) INTO row_count
    FROM sysml2.validate_references_in_commit(proj, c12) validation
    WHERE (validation.source_identity = e3 AND validation.target_identity = 'e2222222-0000-0000-0000-000000000000' AND validation.problem = 'wrong-type')
       OR (validation.source_identity = e4 AND validation.target_identity = e5 AND validation.problem = 'dangling');

    IF row_count <> 2
       OR (SELECT count(*) FROM sysml2.validate_references_in_commit(proj, c12)) <> 2 THEN
        RAISE EXCEPTION 'FAIL 13a: incremental tier does not report exactly c12''s wrong-type/dangling pair';
    END IF;
    RAISE NOTICE 'PASS 13a: incremental tier catches the change set''s outgoing problems';

    -- 13b. A healthy commit validates clean incrementally.
    INSERT INTO sysml2.commit (id, project_id, created, description, model_version_id)
    VALUES (c13, proj, '2026-01-01T18:00:00Z', 'add membership + referencing package', 1);

    INSERT INTO sysml2.commit_parent (commit_id, parent_commit_id, ordinal) VALUES (c13, c2, 0);

    INSERT INTO sysml2.data_identity (id, project_id, class_kind) VALUES
        (e6, proj, (SELECT id FROM sysml2.class_kind WHERE name = 'Package')),
        (e7, proj, (SELECT id FROM sysml2.class_kind WHERE name = 'OwningMembership'));

    INSERT INTO sysml2.element_version
        (project_id, version_id, identity_id, commit_id, class_kind, tombstone,
         element_id, declared_name, is_implied_included, owning_relationship, stored_json)
    VALUES
        (proj, 'ac111111-0000-0000-0000-000000000000', e7, c13,
         (SELECT id FROM sysml2.class_kind WHERE name = 'OwningMembership'), false,
         'e7777777-0000-0000-0000-000000000000', 'm', false, NULL, '{}'),

        (proj, 'ac222222-0000-0000-0000-000000000000', e6, c13,
         (SELECT id FROM sysml2.class_kind WHERE name = 'Package'), false,
         'e6666666-0000-0000-0000-000000000000', 'Owned', false, e7, '{}');

    SELECT count(*) INTO row_count FROM sysml2.validate_references_in_commit(proj, c13);

    IF row_count <> 0 THEN
        RAISE EXCEPTION 'FAIL 13b: healthy commit reported % incremental problems', row_count;
    END IF;
    RAISE NOTICE 'PASS 13b: healthy commit validates clean incrementally';

    -- 13c. Tombstoning e7 breaks UNCHANGED e6's reference: the incremental tier must catch
    --      the reverse direction, and must agree with the full audit pass.
    INSERT INTO sysml2.commit (id, project_id, created, description, model_version_id)
    VALUES (c14, proj, '2026-01-01T19:00:00Z', 'delete the membership only', 1);

    INSERT INTO sysml2.commit_parent (commit_id, parent_commit_id, ordinal) VALUES (c14, c13, 0);

    INSERT INTO sysml2.element_version
        (project_id, version_id, identity_id, commit_id, class_kind, tombstone)
    VALUES
        (proj, 'ac333333-0000-0000-0000-000000000000', e7, c14,
         (SELECT id FROM sysml2.class_kind WHERE name = 'OwningMembership'), true);

    SELECT count(*) INTO row_count
    FROM sysml2.validate_references_in_commit(proj, c14) validation
    WHERE validation.source_identity = e6 AND validation.target_identity = e7 AND validation.problem = 'dangling';

    IF row_count <> 1
       OR (SELECT count(*) FROM sysml2.validate_references_in_commit(proj, c14)) <> 1 THEN
        RAISE EXCEPTION 'FAIL 13c: tombstone''s reverse-direction dangling reference not reported exactly once';
    END IF;

    SELECT count(*) INTO row_count FROM sysml2.validate_references_at_commit(proj, c14);

    IF row_count <> 1 THEN
        RAISE EXCEPTION 'FAIL 13c: full audit pass disagrees with the incremental tier (% rows)', row_count;
    END IF;
    RAISE NOTICE 'PASS 13c: incremental tier catches the reverse direction and agrees with the full pass';
END;
$$;

----------------------------------------------------------------------------------------------
-- COMMIT-IMMUTABILITY SCENARIO
--
-- trg_commit_parent_monotonic proves the commit DAG acyclic via strict timestamps, and the
-- resolvers' fold orders by commit.created — both proofs hold only if a commit row can never
-- change after its parent edges are accepted. Prove trg_commit_immutable fires, on the
-- load-bearing column (created) and on any other column (description): the row is frozen
-- wholesale, per the Clause 7.1.2 mutability table.
----------------------------------------------------------------------------------------------

DO $$
BEGIN
    -- 14a. The load-bearing column: a retroactive change of created would silently break the
    --      DAG acyclicity proof and the "newest ancestor wins" fold.
    BEGIN
        UPDATE sysml2.commit
           SET created = created + interval '1 hour'
         WHERE id = 'c1111111-0000-0000-0000-000000000000';

        RAISE EXCEPTION 'FAIL 14a: UPDATE of commit.created was ACCEPTED';
    EXCEPTION WHEN check_violation THEN
        RAISE NOTICE 'PASS 14a: commit.created UPDATE rejected by trg_commit_immutable';
    END;

    -- 14b. Not just the load-bearing columns: the whole row is immutable.
    BEGIN
        UPDATE sysml2.commit
           SET description = 'rewritten history'
         WHERE id = 'c1111111-0000-0000-0000-000000000000';

        RAISE EXCEPTION 'FAIL 14b: UPDATE of commit.description was ACCEPTED';
    EXCEPTION WHEN check_violation THEN
        RAISE NOTICE 'PASS 14b: commit row is immutable wholesale (description UPDATE rejected)';
    END;
END;
$$;

----------------------------------------------------------------------------------------------
-- TAG SCENARIO — the API's frozen pointers (GET/POST/DELETE /tags).
--
-- Tag is immutable + destructible (Clause 7.1.2 mutability table). Prove the lifecycle: a tag
-- is created against a commit and read back, a tag cannot dangle (FK to commit), and a tag is
-- destructible.
----------------------------------------------------------------------------------------------

DO $$
DECLARE
    proj      constant uuid := '11111111-0000-0000-0000-000000000000';
    c2        constant uuid := 'c2222222-0000-0000-0000-000000000000';
    t1        constant uuid := 'fa111111-0000-0000-0000-000000000000';
    tagged    uuid;
    row_count int;
BEGIN
    -- 15a. Create + read back.
    INSERT INTO sysml2.tag (id, project_id, name, description, tagged_commit_id)
    VALUES (t1, proj, 'v1.0', 'first release of the smoke model', c2);

    SELECT tag.tagged_commit_id INTO tagged FROM sysml2.tag WHERE tag.id = t1 AND tag.name = 'v1.0';

    IF tagged IS DISTINCT FROM c2 THEN
        RAISE EXCEPTION 'FAIL 15a: tag v1.0 does not resolve to c2 (got %)', tagged;
    END IF;
    RAISE NOTICE 'PASS 15a: tag created against a commit and read back';

    -- 15b. A tag cannot point at a commit that does not exist.
    BEGIN
        INSERT INTO sysml2.tag (id, project_id, name, tagged_commit_id)
        VALUES ('fa222222-0000-0000-0000-000000000000', proj, 'dangling',
                'cdeadbee-0000-0000-0000-000000000000');

        RAISE EXCEPTION 'FAIL 15b: tag pointing at a non-existent commit was ACCEPTED';
    EXCEPTION WHEN foreign_key_violation THEN
        RAISE NOTICE 'PASS 15b: dangling tag rejected by FK to commit';
    END;

    -- 15c. Tags are destructible (unlike commits).
    DELETE FROM sysml2.tag WHERE id = t1;

    SELECT count(*) INTO row_count FROM sysml2.tag WHERE id = t1;

    IF row_count <> 0 THEN
        RAISE EXCEPTION 'FAIL 15c: tag not deleted';
    END IF;
    RAISE NOTICE 'PASS 15c: tag deleted (destructible, per the mutability table)';
END;
$$;

----------------------------------------------------------------------------------------------
-- PROJECT-USAGE SCENARIO — ProjectUsageService (getProjectUsages / createProjectUsage /
-- deleteProjectUsage) and GET .../elements/{e}/projectUsage.
--
-- A ProjectUsage is an API data record (§7b): an identity in the >= 1000 class_kind band, one
-- element_version row per commit that changes it, and a project_usage_version row with the typed
-- columns. createProjectUsage is a commit on the branch (c16), deleteProjectUsage a tombstone in
-- a later commit (c17). Reads are AT a commit: c14 sees nothing, c16 the usage, c17 its absence.
----------------------------------------------------------------------------------------------

DO $$
DECLARE
    proj      constant uuid := '11111111-0000-0000-0000-000000000000';
    proj2     constant uuid := '22222222-0000-0000-0000-000000000000';
    cu1       constant uuid := 'cf111111-0000-0000-0000-000000000000';
    c14       constant uuid := 'cd111111-0000-0000-0000-000000000000';
    c16       constant uuid := 'cb222222-0000-0000-0000-000000000000';
    c17       constant uuid := 'cc222222-0000-0000-0000-000000000000';
    e9        constant uuid := 'e9999999-0000-0000-0000-000000000000';
    u1        constant uuid := 'eb111111-0000-0000-0000-000000000000';
    u2        constant uuid := 'eb222222-0000-0000-0000-000000000000';
    e10       constant uuid := 'eb333333-0000-0000-0000-000000000000';
    vu1       constant uuid := 'af111111-0000-0000-0000-000000000000';
    vu2       constant uuid := 'af222222-0000-0000-0000-000000000000';
    vneg      constant uuid := 'af333333-0000-0000-0000-000000000000';
    usage_kind smallint;
    row_count int;
BEGIN
    SELECT id INTO usage_kind FROM sysml2.class_kind WHERE name = 'ProjectUsage';

    INSERT INTO sysml2.project (id, name, created)
    VALUES (proj2, 'UsedLibraryProject', '2026-01-02T00:00:00Z');

    INSERT INTO sysml2.commit (id, project_id, created, description, model_version_id)
    VALUES (cu1, proj2, '2026-01-02T01:00:00Z', 'library release', 1);

    -- The library root's identity; its version row arrives with the deletion scenario.
    INSERT INTO sysml2.data_identity (id, project_id, class_kind)
    VALUES (e9, proj2, (SELECT id FROM sysml2.class_kind WHERE name = 'Package'));

    -- 16a. createProjectUsage(proj, main, usage): one commit whose change set is the usage.
    INSERT INTO sysml2.commit (id, project_id, created, description, model_version_id)
    VALUES (c16, proj, '2026-01-01T21:00:00Z', 'use the library at its release', 1);

    INSERT INTO sysml2.commit_parent (commit_id, parent_commit_id, ordinal) VALUES (c16, c14, 0);

    INSERT INTO sysml2.data_identity (id, project_id, class_kind) VALUES (u1, proj, usage_kind);

    INSERT INTO sysml2.element_version
        (project_id, version_id, identity_id, commit_id, class_kind, tombstone, stored_json)
    VALUES
        (proj, vu1, u1, c16, usage_kind, false,
         '{"@id":"eb111111-0000-0000-0000-000000000000","@type":"ProjectUsage","usedCommit":{"@id":"cf111111-0000-0000-0000-000000000000"},"usedProject":{"@id":"22222222-0000-0000-0000-000000000000"}}');

    INSERT INTO sysml2.project_usage_version (project_id, version_id, used_project, used_project_commit)
    VALUES (proj, vu1, proj2, cu1);

    SELECT count(*) INTO row_count
    FROM sysml2.get_project_usages_at_commit(proj, c16) pu
    WHERE pu.identity_id = u1 AND pu.used_project = proj2 AND pu.used_project_commit = cu1
      AND pu.payload ->> '@type' = 'ProjectUsage';

    IF row_count <> 1 OR (SELECT count(*) FROM sysml2.get_project_usages_at_commit(proj, c16)) <> 1 THEN
        RAISE EXCEPTION 'FAIL 16a: getProjectUsages at c16 does not return exactly the usage pinning % (matching rows: %)', cu1, row_count;
    END IF;

    SELECT count(*) INTO row_count FROM sysml2.get_project_usages_at_commit(proj, c14);

    IF row_count <> 0 THEN
        RAISE EXCEPTION 'FAIL 16a: getProjectUsages at the PARENT commit c14 returned % usages', row_count;
    END IF;
    RAISE NOTICE 'PASS 16a: createProjectUsage is a commit; getProjectUsages sees the usage at c16 and not at c14';

    -- 16b. The pinned commit must exist. The scaffolding rolls back with the failing INSERT.
    BEGIN
        INSERT INTO sysml2.data_identity (id, project_id, class_kind) VALUES (u2, proj, usage_kind);

        INSERT INTO sysml2.element_version
            (project_id, version_id, identity_id, commit_id, class_kind, tombstone, stored_json)
        VALUES (proj, vneg, u2, c16, usage_kind, false, '{}');

        INSERT INTO sysml2.project_usage_version (project_id, version_id, used_project, used_project_commit)
        VALUES (proj, vneg, proj2, 'cdeadbee-0000-0000-0000-000000000000');

        RAISE EXCEPTION 'FAIL 16b: a usage pinning a non-existent commit was ACCEPTED';
    EXCEPTION WHEN foreign_key_violation THEN
        RAISE NOTICE 'PASS 16b: a usage with a dangling used commit is rejected by FK';
    END;

    -- 16c. The PIM constraint usedProject = usedProjectCommit.owningProject: cu1 belongs to proj2.
    BEGIN
        INSERT INTO sysml2.data_identity (id, project_id, class_kind) VALUES (u2, proj, usage_kind);

        INSERT INTO sysml2.element_version
            (project_id, version_id, identity_id, commit_id, class_kind, tombstone, stored_json)
        VALUES (proj, vneg, u2, c16, usage_kind, false, '{}');

        INSERT INTO sysml2.project_usage_version (project_id, version_id, used_project, used_project_commit)
        VALUES (proj, vneg, proj, cu1);

        RAISE EXCEPTION 'FAIL 16c: a usage whose usedProject does not own usedProjectCommit was ACCEPTED';
    EXCEPTION WHEN foreign_key_violation THEN
        RAISE NOTICE 'PASS 16c: usedProject = usedProjectCommit.owningProject is enforced by the composite FK';
    END;

    -- 16d. Shape guards: a record version carries no Element columns; an Element version must.
    BEGIN
        INSERT INTO sysml2.data_identity (id, project_id, class_kind) VALUES (u2, proj, usage_kind);

        INSERT INTO sysml2.element_version
            (project_id, version_id, identity_id, commit_id, class_kind, tombstone, element_id, stored_json)
        VALUES (proj, vneg, u2, c16, usage_kind, false, 'eb222222-0000-0000-0000-000000000000', '{}');

        RAISE EXCEPTION 'FAIL 16d: a ProjectUsage version carrying element_id was ACCEPTED';
    EXCEPTION WHEN check_violation THEN
        NULL;
    END;

    BEGIN
        INSERT INTO sysml2.data_identity (id, project_id, class_kind)
        VALUES (e10, proj, (SELECT id FROM sysml2.class_kind WHERE name = 'Package'));

        INSERT INTO sysml2.element_version
            (project_id, version_id, identity_id, commit_id, class_kind, tombstone, is_implied_included, stored_json)
        VALUES (proj, vneg, e10, c16, (SELECT id FROM sysml2.class_kind WHERE name = 'Package'), false, false, '{}');

        RAISE EXCEPTION 'FAIL 16d: a Package version without element_id was ACCEPTED';
    EXCEPTION WHEN check_violation THEN
        NULL;
    END;
    RAISE NOTICE 'PASS 16d: element_version keeps Element columns off record rows and on element rows';

    -- 16e. deleteProjectUsage(proj, main, u1): a tombstone version in a new commit.
    INSERT INTO sysml2.commit (id, project_id, created, description, model_version_id)
    VALUES (c17, proj, '2026-01-01T22:00:00Z', 'drop the library usage', 1);

    INSERT INTO sysml2.commit_parent (commit_id, parent_commit_id, ordinal) VALUES (c17, c16, 0);

    INSERT INTO sysml2.element_version
        (project_id, version_id, identity_id, commit_id, class_kind, tombstone)
    VALUES (proj, vu2, u1, c17, usage_kind, true);

    IF (SELECT count(*) FROM sysml2.get_project_usages_at_commit(proj, c17)) <> 0
       OR (SELECT count(*) FROM sysml2.get_project_usages_at_commit(proj, c16)) <> 1 THEN
        RAISE EXCEPTION 'FAIL 16e: deleteProjectUsage did not hide the usage at c17 while keeping it at c16';
    END IF;
    RAISE NOTICE 'PASS 16e: deleteProjectUsage is a tombstone commit; the usage is gone at c17 and kept at c16';

    -- 16f. GET .../commits/{c}/elements/{e}/projectUsage: the usage that brings in the library root.
    SELECT count(*) INTO row_count
    FROM sysml2.get_project_usage_for_element_at_commit(proj, c16, e9) pu
    WHERE pu.identity_id = u1;

    IF row_count <> 1
       OR (SELECT count(*) FROM sysml2.get_project_usage_for_element_at_commit(proj, c17, e9)) <> 0 THEN
        RAISE EXCEPTION 'FAIL 16f: the usage originating the library element resolves wrongly (% at c16)', row_count;
    END IF;
    RAISE NOTICE 'PASS 16f: the usage originating a used-project element resolves at c16 and not at c17';

    -- 16g. The element SET read returns Elements only; the record itself reads by id.
    SELECT count(*) INTO row_count
    FROM sysml2.get_elements_at_commit(proj, c16) r
    WHERE r.identity_id = u1;

    IF row_count <> 0
       OR sysml2.get_element_at_commit(proj, c16, u1) ->> '@type' IS DISTINCT FROM 'ProjectUsage' THEN
        RAISE EXCEPTION 'FAIL 16g: set read listed the usage % times, or the by-id read lost it', row_count;
    END IF;
    RAISE NOTICE 'PASS 16g: GET /elements excludes API data records; GET /elements/{id} returns the record';
END;
$$;

----------------------------------------------------------------------------------------------
-- ROOTS SCENARIO — GET /projects/{p}/commits/{c}/roots.
--
-- A root is an element with no owner. The storage query shape: snapshot resolution joined to
-- derived_version on the PROMOTED owner column. At c2 the snapshot is {Package, wheel} and
-- only the Package is a root.
----------------------------------------------------------------------------------------------

DO $$
DECLARE
    proj      constant uuid := '11111111-0000-0000-0000-000000000000';
    c2        constant uuid := 'c2222222-0000-0000-0000-000000000000';
    e1        constant uuid := 'e1111111-0000-0000-0000-000000000000';
    root_count int;
    e1_roots   int;
BEGIN
    SELECT count(*), count(*) FILTER (WHERE r.identity_id = e1) INTO root_count, e1_roots
    FROM sysml2.resolve_commit_state(proj, c2) r
    JOIN sysml2.derived_version dv
      ON dv.project_id = proj AND dv.derived_id = r.derived_id
    WHERE dv.owner IS NULL;

    IF root_count <> 1 OR e1_roots <> 1 THEN
        RAISE EXCEPTION 'FAIL 17: expected exactly the Package as root at c2, got % roots (% matching e1)', root_count, e1_roots;
    END IF;
    RAISE NOTICE 'PASS 17: roots query over the promoted owner column returns exactly the root Package';
END;
$$;

----------------------------------------------------------------------------------------------
-- REVERSE-RELATIONSHIP SCENARIO — GET .../elements/{relatedElementId}/relationships.
--
-- c15 adds a Membership e8 whose relationship_source names the Package (e1) and whose
-- relationship_target names the PartUsage (e2). The API's reverse lookup — "which
-- relationships touch this element?" — is the ix_{link}_target reverse index joined to the
-- snapshot. The wheel's deletion at c3 is invisible here (c3 is not an ancestor of c15).
----------------------------------------------------------------------------------------------

DO $$
DECLARE
    proj      constant uuid := '11111111-0000-0000-0000-000000000000';
    c14       constant uuid := 'cd111111-0000-0000-0000-000000000000';
    c15       constant uuid := 'ce111111-0000-0000-0000-000000000000';
    e1        constant uuid := 'e1111111-0000-0000-0000-000000000000';
    e2        constant uuid := 'e2222222-0000-0000-0000-000000000000';
    e8        constant uuid := 'e8888888-0000-0000-0000-000000000000';
    v8        constant uuid := 'ad111111-0000-0000-0000-000000000000';
    row_count int;
BEGIN
    INSERT INTO sysml2.commit (id, project_id, created, description, model_version_id)
    VALUES (c15, proj, '2026-01-01T20:00:00Z', 'add membership for reverse lookup', 1);

    INSERT INTO sysml2.commit_parent (commit_id, parent_commit_id, ordinal) VALUES (c15, c14, 0);

    INSERT INTO sysml2.data_identity (id, project_id, class_kind)
    VALUES (e8, proj, (SELECT id FROM sysml2.class_kind WHERE name = 'OwningMembership'));

    INSERT INTO sysml2.element_version
        (project_id, version_id, identity_id, commit_id, class_kind, tombstone,
         element_id, is_implied_included, stored_json)
    VALUES
        (proj, v8, e8, c15,
         (SELECT id FROM sysml2.class_kind WHERE name = 'OwningMembership'), false,
         'e8888888-0000-0000-0000-000000000000', false, '{}');

    INSERT INTO sysml2.relationship_source (project_id, version_id, ordinal, target_identity)
    VALUES (proj, v8, 0, e1);

    INSERT INTO sysml2.relationship_target (project_id, version_id, ordinal, target_identity)
    VALUES (proj, v8, 0, e2);

    -- 18a. Reverse lookup by SOURCE: relationships whose source names the Package.
    SELECT count(*) INTO row_count
    FROM sysml2.resolve_commit_state(proj, c15) r
    JOIN sysml2.relationship_source rs
      ON rs.project_id = proj AND rs.version_id = r.version_id
    WHERE rs.target_identity = e1;

    IF row_count <> 1 THEN
        RAISE EXCEPTION 'FAIL 18a: expected exactly 1 relationship with the Package as source, got %', row_count;
    END IF;
    RAISE NOTICE 'PASS 18a: reverse lookup by source finds the membership through the snapshot';

    -- 18b. Reverse lookup by TARGET: relationships whose target names the PartUsage.
    SELECT count(*) INTO row_count
    FROM sysml2.resolve_commit_state(proj, c15) r
    JOIN sysml2.relationship_target rt
      ON rt.project_id = proj AND rt.version_id = r.version_id
    WHERE rt.target_identity = e2;

    IF row_count <> 1 THEN
        RAISE EXCEPTION 'FAIL 18b: expected exactly 1 relationship with the PartUsage as target, got %', row_count;
    END IF;
    RAISE NOTICE 'PASS 18b: reverse lookup by target finds the membership through the snapshot';
END;
$$;

----------------------------------------------------------------------------------------------
-- PIM RECORD READS — the plain CRUD routes (GET/POST/PUT /projects, GET /branches,
-- GET /commits, GET .../changes, /meta/datatypes). Trivial storage, asserted anyway: the
-- devil is in the details.
----------------------------------------------------------------------------------------------

DO $$
DECLARE
    proj      constant uuid := '11111111-0000-0000-0000-000000000000';
    proj2     constant uuid := '22222222-0000-0000-0000-000000000000';
    b1        constant uuid := 'b1111111-0000-0000-0000-000000000000';
    b_new     constant uuid := 'b4444444-0000-0000-0000-000000000000';
    c2        constant uuid := 'c2222222-0000-0000-0000-000000000000';
    v_e1_c2   constant uuid := 'a3333333-0000-0000-0000-000000000000';
    e1        constant uuid := 'e1111111-0000-0000-0000-000000000000';
    txt       text;
    n         int;
    ts        timestamptz;
    head_at   uuid;
    ident     uuid;
BEGIN
    -- 19a. GET /projects + GET /projects/{p}: both smoke projects list and read back by id.
    SELECT count(*) INTO n FROM sysml2.project WHERE id IN (proj, proj2);
    SELECT p.name INTO txt FROM sysml2.project p WHERE p.id = proj;

    IF n <> 2 OR txt IS DISTINCT FROM 'SmokeProject' THEN
        RAISE EXCEPTION 'FAIL 19a: project list/read-back wrong (% rows, name %)', n, txt;
    END IF;
    RAISE NOTICE 'PASS 19a: projects list and read back by id';

    -- 19b. PUT /projects/{p}: Project is mutable — rename and read back, then restore.
    UPDATE sysml2.project SET name = 'SmokeProjectRenamed' WHERE id = proj;

    SELECT p.name INTO txt FROM sysml2.project p WHERE p.id = proj;

    IF txt IS DISTINCT FROM 'SmokeProjectRenamed' THEN
        RAISE EXCEPTION 'FAIL 19b: project rename not visible (got %)', txt;
    END IF;

    UPDATE sysml2.project SET name = 'SmokeProject' WHERE id = proj;
    RAISE NOTICE 'PASS 19b: project update (mutable per the Clause 7.1.2 table) reads back';

    -- 20a. GET /branches/{b}: the branch record resolves name and head.
    SELECT b.name, b.head_commit_id INTO txt, head_at FROM sysml2.branch b WHERE b.id = b1;

    IF txt IS DISTINCT FROM 'main' OR head_at IS DISTINCT FROM c2 THEN
        RAISE EXCEPTION 'FAIL 20a: branch record wrong (name %, head %)', txt, head_at;
    END IF;
    RAISE NOTICE 'PASS 20a: branch record reads back name and head commit';

    -- 20b. A branch without a commit has no head (Branch.head [0..1]); the first commit's
    --      compare-and-swap moves it from NULL.
    INSERT INTO sysml2.branch (id, project_id, name) VALUES (b_new, proj, 'headless');

    UPDATE sysml2.branch SET head_commit_id = c2
    WHERE id = b_new AND head_commit_id IS NOT DISTINCT FROM NULL;
    GET DIAGNOSTICS n = ROW_COUNT;

    SELECT b.head_commit_id INTO head_at FROM sysml2.branch b WHERE b.id = b_new;

    IF n <> 1 OR head_at IS DISTINCT FROM c2 THEN
        RAISE EXCEPTION 'FAIL 20b: headless branch CAS wrong (% rows, head %)', n, head_at;
    END IF;

    DELETE FROM sysml2.branch WHERE id = b_new;
    RAISE NOTICE 'PASS 20b: a branch is created without head and its first CAS moves it from NULL';

    -- 21a. GET /commits/{c}: the commit record itself.
    SELECT c.description, c.created INTO txt, ts FROM sysml2.commit c WHERE c.id = c2;

    IF txt IS DISTINCT FROM 'rename package' OR ts IS DISTINCT FROM '2026-01-01T11:00:00Z'::timestamptz THEN
        RAISE EXCEPTION 'FAIL 21a: commit record wrong (description %, created %)', txt, ts;
    END IF;
    RAISE NOTICE 'PASS 21a: commit record reads back description and created';

    -- 21b. GET .../commits/{c}/changes: the change set of c2 is exactly the Package rename.
    SELECT count(*), min(ev.identity_id::text)::uuid INTO n, ident
    FROM sysml2.element_version ev
    WHERE ev.project_id = proj AND ev.commit_id = c2;

    IF n <> 1 OR ident IS DISTINCT FROM e1 THEN
        RAISE EXCEPTION 'FAIL 21b: change set of c2 wrong (% rows, first %)', n, ident;
    END IF;
    RAISE NOTICE 'PASS 21b: change set of c2 is exactly the renamed Package';

    -- 21c. GET .../changes/{changeId}: one DataVersion by its id, payload intact.
    SELECT ev.stored_json ->> 'declaredName' INTO txt
    FROM sysml2.element_version ev
    WHERE ev.project_id = proj AND ev.version_id = v_e1_c2;

    IF txt IS DISTINCT FROM 'New' THEN
        RAISE EXCEPTION 'FAIL 21c: DataVersion payload wrong (declaredName %)', txt;
    END IF;
    RAISE NOTICE 'PASS 21c: DataVersion by id carries the expected payload';

    -- 22a. GET /meta/datatypes: the registry-frozen metaclass ids are what the registry says.
    SELECT count(*) INTO n
    FROM sysml2.class_kind ck
    WHERE (ck.name, ck.id) IN (('OwningMembership', 116), ('Package', 117), ('PartUsage', 120))
      AND NOT ck.is_abstract;

    IF n <> 3 THEN
        RAISE EXCEPTION 'FAIL 22a: frozen class_kind ids drifted (% of 3 matched)', n;
    END IF;
    RAISE NOTICE 'PASS 22a: class_kind ids match the frozen registry';

    -- 22b. The model_version catalog resolves ordinal 1.
    SELECT count(*) INTO n FROM sysml2.model_version WHERE id = 1;

    IF n <> 1 THEN
        RAISE EXCEPTION 'FAIL 22b: model_version ordinal 1 missing';
    END IF;
    RAISE NOTICE 'PASS 22b: model_version catalog resolves ordinal 1';
END;
$$;

----------------------------------------------------------------------------------------------
-- STORED-QUERY SCENARIO — GET/POST /queries, GET/PUT/DELETE /queries/{q}, and execution
-- (GET .../results). The query table stores the spec's own JSON shape; execution is the §16.4
-- translation: predicates land on class_kind and the promoted derived columns.
----------------------------------------------------------------------------------------------

DO $$
DECLARE
    proj      constant uuid := '11111111-0000-0000-0000-000000000000';
    q1        constant uuid := 'ea111111-0000-0000-0000-000000000000';
    txt       text;
    n         int;
BEGIN
    -- 23a. POST + GET: create a stored query and read its definition back.
    INSERT INTO sysml2.query (id, project_id, name, description, query_json)
    VALUES (q1, proj, 'all-wheels', 'every PartUsage named wheel',
            '{"@type":"Query","select":["@id"],"where":{"@type":"PrimitiveConstraint","property":"name","value":"wheel"}}');

    SELECT q.query_json -> 'where' ->> 'property' INTO txt FROM sysml2.query q WHERE q.id = q1;

    IF txt IS DISTINCT FROM 'name' THEN
        RAISE EXCEPTION 'FAIL 23a: stored query definition did not read back (property %)', txt;
    END IF;
    RAISE NOTICE 'PASS 23a: stored query created and its definition reads back';

    -- 23b. PUT: Query is mutable — update the definition and read it back.
    UPDATE sysml2.query
       SET name = 'all-wheels-v2',
           query_json = jsonb_set(query_json, '{where,value}', '"wheel"'::jsonb)
     WHERE id = q1;

    SELECT q.name INTO txt FROM sysml2.query q WHERE q.id = q1;

    IF txt IS DISTINCT FROM 'all-wheels-v2' THEN
        RAISE EXCEPTION 'FAIL 23b: stored query update did not read back (name %)', txt;
    END IF;
    RAISE NOTICE 'PASS 23b: stored query updated (mutable per the API''s PUT)';

    -- 23c. DELETE: Query is destructible.
    DELETE FROM sysml2.query WHERE id = q1;

    SELECT count(*) INTO n FROM sysml2.query WHERE id = q1;

    IF n <> 0 THEN
        RAISE EXCEPTION 'FAIL 23c: stored query not deleted';
    END IF;
    RAISE NOTICE 'PASS 23c: stored query deleted (destructible per the API''s DELETE)';
END;
$$;

DO $$
DECLARE
    proj      constant uuid := '11111111-0000-0000-0000-000000000000';
    b1        constant uuid := 'b1111111-0000-0000-0000-000000000000';
    e2        constant uuid := 'e2222222-0000-0000-0000-000000000000';
    n         int;
    hits_e2   int;
BEGIN
    -- 24a. Query EXECUTION, end to end: the all-wheels definition translated per §16.4 —
    --      class_kind from the catalog, the name predicate on the promoted derived column,
    --      evaluated over the branch-head state. Exactly the wheel matches.
    SELECT count(*), count(*) FILTER (WHERE bh.identity_id = e2) INTO n, hits_e2
    FROM sysml2.branch_head bh
    JOIN sysml2.element_version ev
      ON ev.project_id = bh.project_id AND ev.version_id = bh.version_id
    JOIN sysml2.derived_version dv
      ON dv.project_id = bh.project_id AND dv.derived_id = bh.derived_id
    WHERE bh.project_id = proj AND bh.branch_id = b1
      AND NOT bh.is_tombstone
      AND ev.class_kind = (SELECT id FROM sysml2.class_kind WHERE name = 'PartUsage')
      AND dv.name = 'wheel';

    IF n <> 1 OR hits_e2 <> 1 THEN
        RAISE EXCEPTION 'FAIL 24a: translated query returned % rows (% matching the wheel)', n, hits_e2;
    END IF;
    RAISE NOTICE 'PASS 24a: translated stored query returns exactly the wheel at branch head';
END;
$$;

----------------------------------------------------------------------------------------------
-- DIFF SCENARIO — GET /commits/{compareCommitId}/diff?baseCommitId=...
--
-- The storage shape: FULL JOIN of two resolved snapshots on identity. Between c1 and c2 only
-- the Package changed (the rename); the wheel resolves to the SAME version row in both.
----------------------------------------------------------------------------------------------

DO $$
DECLARE
    proj      constant uuid := '11111111-0000-0000-0000-000000000000';
    c1        constant uuid := 'c1111111-0000-0000-0000-000000000000';
    c2        constant uuid := 'c2222222-0000-0000-0000-000000000000';
    e1        constant uuid := 'e1111111-0000-0000-0000-000000000000';
    changed   int;
    added     int;
    removed   int;
    e1_hits   int;
BEGIN
    SELECT count(*) FILTER (WHERE b.version_id IS NOT NULL AND c.version_id IS NOT NULL
                              AND b.version_id <> c.version_id),
           count(*) FILTER (WHERE b.version_id IS NULL),
           count(*) FILTER (WHERE c.version_id IS NULL),
           count(*) FILTER (WHERE b.version_id IS NOT NULL AND c.version_id IS NOT NULL
                              AND b.version_id <> c.version_id AND identity_id = e1)
      INTO changed, added, removed, e1_hits
    FROM sysml2.resolve_commit_state(proj, c2) c
    FULL JOIN sysml2.resolve_commit_state(proj, c1) b USING (identity_id);

    IF changed <> 1 OR added <> 0 OR removed <> 0 OR e1_hits <> 1 THEN
        RAISE EXCEPTION 'FAIL 25a: diff c1->c2 wrong (changed %, added %, removed %, e1 %)',
            changed, added, removed, e1_hits;
    END IF;
    RAISE NOTICE 'PASS 25a: diff of two resolved snapshots reports exactly the renamed Package';
END;
$$;

----------------------------------------------------------------------------------------------
-- PROJECT-DELETION SCENARIO — DELETE /projects/{p}, the documented ordered procedure.
--
-- The library project (proj2) gets a small model, a branch, a tag, and a CHECKPOINT. Then:
-- the inbound usage HISTORY of proj (PASS 16, pinned at cu1) blocks deletion through the commit
-- FK (26a); after the administrative purge of that history, a direct DELETE is STILL blocked —
-- commit_checkpoint_registry's NO ACTION FK to commit is exactly the out-of-order guard the
-- procedure comment promises (26b; this FK is why the registry line is part of the documented
-- order); the full ordered procedure then completes, and the neighbor project is untouched (26c).
----------------------------------------------------------------------------------------------

DO $$
DECLARE
    proj      constant uuid := '11111111-0000-0000-0000-000000000000';
    proj2     constant uuid := '22222222-0000-0000-0000-000000000000';
    cu1       constant uuid := 'cf111111-0000-0000-0000-000000000000';
    e9        constant uuid := 'e9999999-0000-0000-0000-000000000000';
    v9        constant uuid := 'ae111111-0000-0000-0000-000000000000';
    d9        constant uuid := 'df111111-0000-0000-0000-000000000000';
    b3        constant uuid := 'ba111111-0000-0000-0000-000000000000';
    t2        constant uuid := 'fb111111-0000-0000-0000-000000000000';
    neighbor_versions_before int;
    neighbor_versions_after  int;
    n         int;
BEGIN
    -- Give the library project a small but complete footprint: stored + derived state for the
    -- identity PASS 16 created, a link row, a branch with overlay, a tag, and a checkpoint.
    INSERT INTO sysml2.element_version
        (project_id, version_id, identity_id, commit_id, class_kind, tombstone,
         element_id, declared_name, is_implied_included, stored_json)
    VALUES
        (proj2, v9, e9, cu1, (SELECT id FROM sysml2.class_kind WHERE name = 'Package'), false,
         'e9999999-0000-0000-0000-000000000000', 'LibRoot', false,
         '{"@id":"e9999999-0000-0000-0000-000000000000","@type":"Package","declaredName":"LibRoot"}');

    INSERT INTO sysml2.derived_version
        (project_id, derived_id, identity_id, commit_id, owner, qualified_name, name, derived_json)
    VALUES
        (proj2, d9, e9, cu1, NULL, 'LibRoot', 'LibRoot',
         '{"qualifiedName":"LibRoot","name":"LibRoot","owner":null}');

    INSERT INTO sysml2.element_owned_relationship (project_id, version_id, ordinal, target_identity)
    VALUES (proj2, v9, 0, e9);

    INSERT INTO sysml2.branch (id, project_id, name, head_commit_id)
    VALUES (b3, proj2, 'lib-main', cu1);

    INSERT INTO sysml2.branch_head (project_id, branch_id, identity_id, version_id, derived_id)
    VALUES (proj2, b3, e9, v9, d9);

    INSERT INTO sysml2.tag (id, project_id, name, tagged_commit_id)
    VALUES (t2, proj2, 'lib-v1', cu1);

    PERFORM sysml2.build_commit_checkpoint(proj2, cu1);

    -- 26a. The inbound usage history of proj (PASS 16) blocks deletion of the used project, even
    --      though the usage is tombstoned at proj's head: history pins cu1 forever.
    BEGIN
        DELETE FROM sysml2.project WHERE id = proj2;

        RAISE EXCEPTION 'FAIL 26a: deleting a USED project was ACCEPTED';
    EXCEPTION WHEN foreign_key_violation THEN
        RAISE NOTICE 'PASS 26a: inbound project_usage_version history blocks deletion of the used project';
    END;

    -- The administrative purge (data_identity DDL comment, step 0): drop the using project's
    -- usage history; the subtype rows cascade from element_version.
    DELETE FROM sysml2.element_version
    WHERE project_id = proj
      AND class_kind = (SELECT id FROM sysml2.class_kind WHERE name = 'ProjectUsage');

    SELECT count(*) INTO neighbor_versions_before
    FROM sysml2.element_version WHERE project_id = proj;

    -- 26b. Out-of-order deletion is still blocked, loudly: the checkpoint registry's
    --      NO ACTION FK to commit refuses the cascade — the guard that makes the ordered
    --      procedure's registry step mandatory.
    BEGIN
        DELETE FROM sysml2.project WHERE id = proj2;

        RAISE EXCEPTION 'FAIL 26b: out-of-order project deletion was ACCEPTED';
    EXCEPTION WHEN foreign_key_violation THEN
        RAISE NOTICE 'PASS 26b: out-of-order deletion blocked by the NO ACTION FKs';
    END;

    -- 26c. The documented ordered procedure (data_identity DDL comment), verbatim order.
    DELETE FROM sysml2.element_owned_relationship       WHERE project_id = proj2;
    DELETE FROM sysml2.external_relationship_version    WHERE project_id = proj2;
    DELETE FROM sysml2.external_data_version            WHERE project_id = proj2;
    DELETE FROM sysml2.project_usage_version            WHERE project_id = proj2;
    DELETE FROM sysml2.derived_version                  WHERE project_id = proj2;
    DELETE FROM sysml2.element_version                  WHERE project_id = proj2;
    DELETE FROM sysml2.branch_head                      WHERE project_id = proj2;
    DELETE FROM sysml2.commit_checkpoint                WHERE project_id = proj2;
    DELETE FROM sysml2.commit_checkpoint_registry       WHERE project_id = proj2;
    DELETE FROM sysml2.data_identity                    WHERE project_id = proj2;
    DELETE FROM sysml2.project                          WHERE id = proj2;

    SELECT (SELECT count(*) FROM sysml2.project        WHERE id = proj2)
         + (SELECT count(*) FROM sysml2.commit         WHERE project_id = proj2)
         + (SELECT count(*) FROM sysml2.branch         WHERE project_id = proj2)
         + (SELECT count(*) FROM sysml2.tag            WHERE project_id = proj2)
         + (SELECT count(*) FROM sysml2.data_identity  WHERE project_id = proj2)
         + (SELECT count(*) FROM sysml2.element_version WHERE project_id = proj2)
         + (SELECT count(*) FROM sysml2.derived_version WHERE project_id = proj2)
         + (SELECT count(*) FROM sysml2.branch_head    WHERE project_id = proj2)
         + (SELECT count(*) FROM sysml2.commit_checkpoint          WHERE project_id = proj2)
         + (SELECT count(*) FROM sysml2.commit_checkpoint_registry WHERE project_id = proj2)
      INTO n;

    SELECT count(*) INTO neighbor_versions_after
    FROM sysml2.element_version WHERE project_id = proj;

    IF n <> 0 OR neighbor_versions_after <> neighbor_versions_before THEN
        RAISE EXCEPTION 'FAIL 26c: ordered deletion left % rows, neighbor % -> %',
            n, neighbor_versions_before, neighbor_versions_after;
    END IF;
    RAISE NOTICE 'PASS 26c: ordered project deletion completes; the neighbor project is intact';
END;
$$;

----------------------------------------------------------------------------------------------
-- REF SOFT-DELETE SCENARIO — the audit-preserving deletion protocol for CommitReferences.
--
-- The API's DELETE on a branch/tag is the spec's RECORDED EVENT (Branch.deleted /
-- Tag.deleted are spec properties): soft-delete the ref row so the audit story survives
-- (name, lifetime, final head), purge only the branch_head overlay (a rebuildable cache).
-- The live-only partial unique index makes the retired name immediately reusable — without
-- it, name reuse would fail and push implementations toward the audit-hostile hard DELETE,
-- which is reserved for administrative purge.
----------------------------------------------------------------------------------------------

DO $$
DECLARE
    proj      constant uuid := '11111111-0000-0000-0000-000000000000';
    c2        constant uuid := 'c2222222-0000-0000-0000-000000000000';
    b4        constant uuid := 'bb111111-0000-0000-0000-000000000000';
    b5        constant uuid := 'bc111111-0000-0000-0000-000000000000';
    e1        constant uuid := 'e1111111-0000-0000-0000-000000000000';
    t3        constant uuid := 'fc111111-0000-0000-0000-000000000000';
    t4        constant uuid := 'fd111111-0000-0000-0000-000000000000';
    n         int;
    audit_head uuid;
BEGIN
    -- A short-lived feature branch with one overlay row.
    INSERT INTO sysml2.branch (id, project_id, name, head_commit_id)
    VALUES (b4, proj, 'feature/x', c2);

    INSERT INTO sysml2.branch_head (project_id, branch_id, identity_id, version_id, derived_id)
    VALUES (proj, b4, e1, 'a3333333-0000-0000-0000-000000000000', 'd3333333-0000-0000-0000-000000000000');

    -- 27a. The API delete: soft-delete the ref, purge the overlay. The audit record — name,
    --      final head, deletion time — survives; the cache is gone.
    UPDATE sysml2.branch SET deleted = now() WHERE id = b4;
    DELETE FROM sysml2.branch_head WHERE project_id = proj AND branch_id = b4;

    SELECT b.head_commit_id INTO audit_head
    FROM sysml2.branch b
    WHERE b.id = b4 AND b.name = 'feature/x' AND b.deleted IS NOT NULL;

    SELECT count(*) INTO n FROM sysml2.branch_head WHERE project_id = proj AND branch_id = b4;

    IF audit_head IS DISTINCT FROM c2 OR n <> 0 THEN
        RAISE EXCEPTION 'FAIL 27a: soft delete lost the audit record (head %) or kept overlay (% rows)', audit_head, n;
    END IF;
    RAISE NOTICE 'PASS 27a: soft-deleted branch keeps its audit record; overlay purged';

    -- 27b. The retired name is immediately reusable — live-only uniqueness.
    INSERT INTO sysml2.branch (id, project_id, name, head_commit_id)
    VALUES (b5, proj, 'feature/x', c2);

    SELECT count(*) INTO n FROM sysml2.branch b WHERE b.project_id = proj AND b.name = 'feature/x';

    IF n <> 2 THEN
        RAISE EXCEPTION 'FAIL 27b: expected retired + live branch under the same name, got %', n;
    END IF;

    -- ...while two LIVE branches with one name are still rejected.
    BEGIN
        INSERT INTO sysml2.branch (id, project_id, name, head_commit_id)
        VALUES ('bd111111-0000-0000-0000-000000000000', proj, 'feature/x', c2);

        RAISE EXCEPTION 'FAIL 27b: duplicate LIVE branch name was ACCEPTED';
    EXCEPTION WHEN unique_violation THEN
        NULL;
    END;
    RAISE NOTICE 'PASS 27b: retired branch name reusable; duplicate live names still rejected';

    -- 27c. Same protocol for tags.
    INSERT INTO sysml2.tag (id, project_id, name, tagged_commit_id) VALUES (t3, proj, 'audit-tag', c2);

    UPDATE sysml2.tag SET deleted = now() WHERE id = t3;

    INSERT INTO sysml2.tag (id, project_id, name, tagged_commit_id) VALUES (t4, proj, 'audit-tag', c2);

    SELECT count(*) INTO n FROM sysml2.tag t WHERE t.project_id = proj AND t.name = 'audit-tag';

    IF n <> 2 THEN
        RAISE EXCEPTION 'FAIL 27c: expected retired + live tag under the same name, got %', n;
    END IF;
    RAISE NOTICE 'PASS 27c: soft-deleted tag keeps its record; the name is reusable';
END;
$$;

----------------------------------------------------------------------------------------------
-- EXTERNAL-RELATIONSHIP SCENARIO — ExternalRelationshipService (getExternalRelationships,
-- getExternalRelationshipsByElement, getExternalRelationshipById, createExternalRelationship,
-- deleteExternalRelationship).
--
-- c18 creates an ExternalData x1 and an ExternalRelationship r1 (elementEnd = the Package e1,
-- externalDataEnd = x1), plus two deliberately broken relationships for the validators: r2 whose
-- externalDataEnd names a PartUsage, r3 whose elementEnd names an identity without any version.
-- c19 tombstones x1 (r1 and r3 left dangling — the incoming validation arm); c20 tombstones r1.
----------------------------------------------------------------------------------------------

DO $$
DECLARE
    proj      constant uuid := '11111111-0000-0000-0000-000000000000';
    c17       constant uuid := 'cc222222-0000-0000-0000-000000000000';
    c18       constant uuid := 'cd222222-0000-0000-0000-000000000000';
    c19       constant uuid := 'ce222222-0000-0000-0000-000000000000';
    c20       constant uuid := 'cf222222-0000-0000-0000-000000000000';
    e1        constant uuid := 'e1111111-0000-0000-0000-000000000000';
    e2        constant uuid := 'e2222222-0000-0000-0000-000000000000';
    e11       constant uuid := 'ec222222-0000-0000-0000-000000000000';   -- identity without a version
    x1        constant uuid := 'ec111111-0000-0000-0000-000000000000';
    r1        constant uuid := 'ed111111-0000-0000-0000-000000000000';
    r2        constant uuid := 'ed222222-0000-0000-0000-000000000000';
    r3        constant uuid := 'ed333333-0000-0000-0000-000000000000';
    vx1       constant uuid := 'b0111111-0000-0000-0000-000000000000';
    vr1       constant uuid := 'b0222222-0000-0000-0000-000000000000';
    vr2       constant uuid := 'b0333333-0000-0000-0000-000000000000';
    vr3       constant uuid := 'b0444444-0000-0000-0000-000000000000';
    vx2       constant uuid := 'b0555555-0000-0000-0000-000000000000';
    vr4       constant uuid := 'b0666666-0000-0000-0000-000000000000';
    data_kind smallint;
    rel_kind  smallint;
    row_count int;
    other_count int;
BEGIN
    SELECT id INTO data_kind FROM sysml2.class_kind WHERE name = 'ExternalData';
    SELECT id INTO rel_kind  FROM sysml2.class_kind WHERE name = 'ExternalRelationship';

    -- 28a. createExternalRelationship(proj, main, r1) with its ExternalData, in one commit.
    INSERT INTO sysml2.commit (id, project_id, created, description, model_version_id)
    VALUES (c18, proj, '2026-01-01T23:00:00Z', 'trace the package to an external requirement', 1);

    INSERT INTO sysml2.commit_parent (commit_id, parent_commit_id, ordinal) VALUES (c18, c17, 0);

    INSERT INTO sysml2.data_identity (id, project_id, class_kind) VALUES
        (x1, proj, data_kind),
        (r1, proj, rel_kind),
        (r2, proj, rel_kind),
        (r3, proj, rel_kind),
        (e11, proj, (SELECT id FROM sysml2.class_kind WHERE name = 'Package'));

    INSERT INTO sysml2.element_version
        (project_id, version_id, identity_id, commit_id, class_kind, tombstone, stored_json)
    VALUES
        (proj, vx1, x1, c18, data_kind, false,
         '{"@id":"ec111111-0000-0000-0000-000000000000","@type":"ExternalData","resourceIdentifier":"https://example.org/requirements/42"}'),
        (proj, vr1, r1, c18, rel_kind, false,
         '{"@id":"ed111111-0000-0000-0000-000000000000","@type":"ExternalRelationship","elementEnd":{"@id":"e1111111-0000-0000-0000-000000000000"},"externalDataEnd":{"@id":"ec111111-0000-0000-0000-000000000000"},"language":"sysml","specification":"satisfies"}'),
        (proj, vr2, r2, c18, rel_kind, false,
         '{"@id":"ed222222-0000-0000-0000-000000000000","@type":"ExternalRelationship","elementEnd":{"@id":"e1111111-0000-0000-0000-000000000000"},"externalDataEnd":{"@id":"e2222222-0000-0000-0000-000000000000"},"language":null,"specification":null}'),
        (proj, vr3, r3, c18, rel_kind, false,
         '{"@id":"ed333333-0000-0000-0000-000000000000","@type":"ExternalRelationship","elementEnd":{"@id":"ec222222-0000-0000-0000-000000000000"},"externalDataEnd":{"@id":"ec111111-0000-0000-0000-000000000000"},"language":null,"specification":null}');

    INSERT INTO sysml2.external_data_version (project_id, version_id, resource_identifier)
    VALUES (proj, vx1, 'https://example.org/requirements/42');

    INSERT INTO sysml2.external_relationship_version
        (project_id, version_id, element_end, external_data_end, language, specification)
    VALUES
        (proj, vr1, e1, x1, 'sysml', 'satisfies'),
        (proj, vr2, e1, e2, NULL, NULL),
        (proj, vr3, e11, x1, NULL, NULL);

    SELECT count(*) INTO row_count
    FROM sysml2.get_external_relationships_at_commit(proj, c18) er
    WHERE er.identity_id = r1 AND er.element_end = e1 AND er.external_data_end = x1
      AND er.payload ->> '@type' = 'ExternalRelationship' AND er.payload ->> 'specification' = 'satisfies';

    SELECT count(*) INTO other_count FROM sysml2.get_external_relationships_at_commit(proj, c18);

    IF row_count <> 1 OR other_count <> 3
       OR (SELECT count(*) FROM sysml2.get_external_relationships_at_commit(proj, c17)) <> 0 THEN
        RAISE EXCEPTION 'FAIL 28a: getExternalRelationships at c18 returned % rows (% matching r1); expected 3 and 1, none at c17', other_count, row_count;
    END IF;
    RAISE NOTICE 'PASS 28a: createExternalRelationship is a commit; getExternalRelationships reads the relationships at c18 and not at c17';

    -- 28b. getExternalRelationshipsByElement: the Package has r1 and r2, the PartUsage none.
    SELECT count(*) INTO row_count
    FROM sysml2.get_external_relationships_by_element_at_commit(proj, c18, e1);

    SELECT count(*) INTO other_count
    FROM sysml2.get_external_relationships_by_element_at_commit(proj, c18, e2);

    IF row_count <> 2 OR other_count <> 0 THEN
        RAISE EXCEPTION 'FAIL 28b: by-element lookup returned % for the Package and % for the PartUsage', row_count, other_count;
    END IF;
    RAISE NOTICE 'PASS 28b: getExternalRelationshipsByElement finds the relationships through the reverse index and the snapshot';

    -- 28c. getExternalRelationshipById and the ExternalData by id are the element by-id read.
    IF sysml2.get_element_at_commit(proj, c18, r1) -> 'externalDataEnd' ->> '@id' IS DISTINCT FROM x1::text
       OR sysml2.get_element_at_commit(proj, c18, x1) ->> 'resourceIdentifier' IS DISTINCT FROM 'https://example.org/requirements/42' THEN
        RAISE EXCEPTION 'FAIL 28c: by-id reads of the relationship or its external data lost their payload';
    END IF;
    RAISE NOTICE 'PASS 28c: getExternalRelationshipById and the ExternalData read by id return the record payloads';

    -- 28d. Validation: r2 names a PartUsage as externalDataEnd (wrong-type), r3 an identity with
    --      no live version as elementEnd (dangling); both tiers agree.
    SELECT count(*) INTO row_count
    FROM sysml2.validate_references_in_commit(proj, c18) v
    WHERE (v.source_table, v.source_column, v.source_identity, v.target_identity, v.problem)
          IN (('external_relationship_version', 'external_data_end', r2, e2, 'wrong-type'),
              ('external_relationship_version', 'element_end', r3, e11, 'dangling'));

    SELECT count(*) INTO other_count FROM sysml2.validate_references_in_commit(proj, c18);

    IF row_count <> 2 OR other_count <> 2 THEN
        RAISE EXCEPTION 'FAIL 28d: incremental validation at c18 reported % findings, % of them expected', other_count, row_count;
    END IF;

    SELECT count(*) INTO row_count
    FROM sysml2.validate_references_at_commit(proj, c18) v
    WHERE v.source_table = 'external_relationship_version'
      AND (v.source_column, v.source_identity, v.target_identity, v.problem)
          IN (('external_data_end', r2, e2, 'wrong-type'), ('element_end', r3, e11, 'dangling'));

    SELECT count(*) INTO other_count
    FROM sysml2.validate_references_at_commit(proj, c18) v
    WHERE v.source_table = 'external_relationship_version';

    IF row_count <> 2 OR other_count <> 2 THEN
        RAISE EXCEPTION 'FAIL 28d: full validation at c18 reported % relationship findings, % of them expected', other_count, row_count;
    END IF;

    -- Tombstoning the ExternalData leaves r1 and r3 dangling: the incoming arm catches both.
    INSERT INTO sysml2.commit (id, project_id, created, description, model_version_id)
    VALUES (c19, proj, '2026-01-01T23:30:00Z', 'retire the external requirement', 1);

    INSERT INTO sysml2.commit_parent (commit_id, parent_commit_id, ordinal) VALUES (c19, c18, 0);

    INSERT INTO sysml2.element_version
        (project_id, version_id, identity_id, commit_id, class_kind, tombstone)
    VALUES (proj, vx2, x1, c19, data_kind, true);

    SELECT count(*) INTO row_count
    FROM sysml2.validate_references_in_commit(proj, c19) v
    WHERE v.source_table = 'external_relationship_version' AND v.source_column = 'external_data_end'
      AND v.source_identity IN (r1, r3) AND v.target_identity = x1 AND v.problem = 'dangling';

    SELECT count(*) INTO other_count FROM sysml2.validate_references_in_commit(proj, c19);

    IF row_count <> 2 OR other_count <> 2 THEN
        RAISE EXCEPTION 'FAIL 28d: tombstoning the ExternalData reported % findings, % of them the dangling holders', other_count, row_count;
    END IF;
    RAISE NOTICE 'PASS 28d: both validation tiers type-check externalDataEnd, flag a dangling elementEnd, and catch holders a tombstone leaves dangling';

    -- 28e. deleteExternalRelationship(proj, main, r1): a tombstone version in a new commit.
    INSERT INTO sysml2.commit (id, project_id, created, description, model_version_id)
    VALUES (c20, proj, '2026-01-01T23:45:00Z', 'drop the trace', 1);

    INSERT INTO sysml2.commit_parent (commit_id, parent_commit_id, ordinal) VALUES (c20, c19, 0);

    INSERT INTO sysml2.element_version
        (project_id, version_id, identity_id, commit_id, class_kind, tombstone)
    VALUES (proj, vr4, r1, c20, rel_kind, true);

    SELECT count(*) INTO row_count
    FROM sysml2.get_external_relationships_at_commit(proj, c20) er
    WHERE er.identity_id = r1;

    SELECT count(*) INTO other_count
    FROM sysml2.get_external_relationships_by_element_at_commit(proj, c20, e1);

    IF row_count <> 0 OR other_count <> 1
       OR (SELECT count(*) FROM sysml2.get_external_relationships_at_commit(proj, c18) er WHERE er.identity_id = r1) <> 1
       OR sysml2.get_element_at_commit(proj, c19, x1) IS NOT NULL THEN
        RAISE EXCEPTION 'FAIL 28e: deleteExternalRelationship left r1 visible at c20 (% rows, % by element) or kept it off c18', row_count, other_count;
    END IF;
    RAISE NOTICE 'PASS 28e: deleteExternalRelationship is a tombstone commit; r1 is gone at c20 and kept at c18';
END;
$$;

----------------------------------------------------------------------------------------------
-- DERIVED-REDEFINITION SCENARIO — a column whose property a derived property redefines holds
-- no value for the class kinds owning that derived property, and is required (when [1..1]) for
-- every other kind: OwningMembership::ownedMemberElement (memberElement), OwningMembership::
-- ownedMemberName (memberName), ReferenceSubsetting::referencingFeature (subsettingFeature, and
-- through it specific) and Usage::mayTimeVary (isVariable). Each subtype row carries its
-- element's class_kind, pinned to the version row by the composite FK.
----------------------------------------------------------------------------------------------

DO $$
DECLARE
    proj            constant uuid := '11111111-0000-0000-0000-000000000000';
    c20             constant uuid := 'cf222222-0000-0000-0000-000000000000';
    c21             constant uuid := 'c0333333-0000-0000-0000-000000000000';
    e2              constant uuid := 'e2222222-0000-0000-0000-000000000000';
    m1              constant uuid := 'ee111111-0000-0000-0000-000000000000';
    s1              constant uuid := 'ee222222-0000-0000-0000-000000000000';
    u1              constant uuid := 'ee333333-0000-0000-0000-000000000000';
    m2              constant uuid := 'ee444444-0000-0000-0000-000000000000';
    f2              constant uuid := 'ee555555-0000-0000-0000-000000000000';
    vm1             constant uuid := 'b0777777-0000-0000-0000-000000000000';
    vs1             constant uuid := 'b0888888-0000-0000-0000-000000000000';
    vu1             constant uuid := 'b0999999-0000-0000-0000-000000000000';
    vm2             constant uuid := 'b0aaaaaa-0000-0000-0000-000000000000';
    vf2             constant uuid := 'b0bbbbbb-0000-0000-0000-000000000000';
    owning_kind     smallint;
    reference_kind  smallint;
    part_usage_kind smallint;
    membership_kind smallint;
    feature_kind    smallint;
    row_count       int;
BEGIN
    SELECT id INTO owning_kind     FROM sysml2.class_kind WHERE name = 'OwningMembership';
    SELECT id INTO reference_kind  FROM sysml2.class_kind WHERE name = 'ReferenceSubsetting';
    SELECT id INTO part_usage_kind FROM sysml2.class_kind WHERE name = 'PartUsage';
    SELECT id INTO membership_kind FROM sysml2.class_kind WHERE name = 'Membership';
    SELECT id INTO feature_kind    FROM sysml2.class_kind WHERE name = 'Feature';

    INSERT INTO sysml2.commit (id, project_id, created, description, model_version_id)
    VALUES (c21, proj, '2026-01-02T00:00:00Z', 'store rows whose redefined values are derived', 1);

    INSERT INTO sysml2.commit_parent (commit_id, parent_commit_id, ordinal) VALUES (c21, c20, 0);

    INSERT INTO sysml2.data_identity (id, project_id, class_kind) VALUES
        (m1, proj, owning_kind),
        (s1, proj, reference_kind),
        (u1, proj, part_usage_kind),
        (m2, proj, membership_kind),
        (f2, proj, feature_kind);

    INSERT INTO sysml2.element_version
        (project_id, version_id, identity_id, commit_id, class_kind, tombstone,
         element_id, is_implied_included, stored_json)
    VALUES
        (proj, vm1, m1, c21, owning_kind,     false, 'ee111111-0000-0000-0000-000000000000', false, '{}'),
        (proj, vs1, s1, c21, reference_kind,  false, 'ee222222-0000-0000-0000-000000000000', false, '{}'),
        (proj, vu1, u1, c21, part_usage_kind, false, 'ee333333-0000-0000-0000-000000000000', false, '{}'),
        (proj, vm2, m2, c21, membership_kind, false, 'ee444444-0000-0000-0000-000000000000', false, '{}'),
        (proj, vf2, f2, c21, feature_kind,    false, 'ee555555-0000-0000-0000-000000000000', false, '{}');

    -- 29a. A [1..1] column no derived property redefines stays NOT NULL.
    BEGIN
        INSERT INTO sysml2.subsetting_version (project_id, version_id, class_kind) VALUES (proj, vs1, reference_kind);

        RAISE EXCEPTION 'FAIL 29a: subsetting_version row without subsetted_feature was ACCEPTED';
    EXCEPTION WHEN not_null_violation THEN
        RAISE NOTICE 'PASS 29a: subsetted_feature stays NOT NULL';
    END;

    -- 29b. A deriving kind must not store the derived value of a [1..1] property.
    BEGIN
        INSERT INTO sysml2.membership_version (project_id, version_id, class_kind, member_element)
        VALUES (proj, vm1, owning_kind, e2);

        RAISE EXCEPTION 'FAIL 29b: OwningMembership row storing member_element was ACCEPTED';
    EXCEPTION WHEN check_violation THEN
        RAISE NOTICE 'PASS 29b: an OwningMembership cannot store its derived member_element';
    END;

    -- 29c. A deriving kind must not store the derived value of a [0..1] property either.
    BEGIN
        INSERT INTO sysml2.membership_version (project_id, version_id, class_kind, member_name)
        VALUES (proj, vm1, owning_kind, 'wheel');

        RAISE EXCEPTION 'FAIL 29c: OwningMembership row storing member_name was ACCEPTED';
    EXCEPTION WHEN check_violation THEN
        RAISE NOTICE 'PASS 29c: an OwningMembership cannot store its derived member_name';
    END;

    -- 29d. A kind that stores the value must supply it.
    BEGIN
        INSERT INTO sysml2.membership_version (project_id, version_id, class_kind) VALUES (proj, vm2, membership_kind);

        RAISE EXCEPTION 'FAIL 29d: Membership row without member_element was ACCEPTED';
    EXCEPTION WHEN check_violation THEN
        RAISE NOTICE 'PASS 29d: a Membership must store member_element';
    END;

    -- 29e. The same holds where the UML default no longer applies.
    BEGIN
        INSERT INTO sysml2.feature_version (project_id, version_id, class_kind) VALUES (proj, vf2, feature_kind);

        RAISE EXCEPTION 'FAIL 29e: Feature row without is_variable was ACCEPTED';
    EXCEPTION WHEN check_violation THEN
        RAISE NOTICE 'PASS 29e: a Feature must store is_variable';
    END;

    -- 29f. A subtype row cannot claim a metaclass other than its version's.
    BEGIN
        INSERT INTO sysml2.membership_version (project_id, version_id, class_kind) VALUES (proj, vm2, owning_kind);

        RAISE EXCEPTION 'FAIL 29f: membership_version row with a mismatched class_kind was ACCEPTED';
    EXCEPTION WHEN foreign_key_violation THEN
        RAISE NOTICE 'PASS 29f: a subtype row''s class_kind must match its element_version row';
    END;

    -- 29g. Each kind is accepted with exactly the values it stores.
    INSERT INTO sysml2.membership_version (project_id, version_id, class_kind) VALUES (proj, vm1, owning_kind);
    INSERT INTO sysml2.membership_version (project_id, version_id, class_kind, member_element, member_name)
    VALUES (proj, vm2, membership_kind, e2, 'wheel');
    INSERT INTO sysml2.specialization_version (project_id, version_id, class_kind, general) VALUES (proj, vs1, reference_kind, e2);
    INSERT INTO sysml2.subsetting_version (project_id, version_id, class_kind, subsetted_feature) VALUES (proj, vs1, reference_kind, e2);
    INSERT INTO sysml2.feature_version (project_id, version_id, class_kind) VALUES (proj, vu1, part_usage_kind);
    INSERT INTO sysml2.feature_version (project_id, version_id, class_kind, is_variable) VALUES (proj, vf2, feature_kind, false);

    SELECT count(*) INTO row_count
    FROM sysml2.membership_version mv
    WHERE mv.project_id = proj
      AND ((mv.version_id = vm1 AND mv.member_element IS NULL AND mv.member_name IS NULL)
           OR (mv.version_id = vm2 AND mv.member_element = e2 AND mv.member_name = 'wheel'));

    IF row_count <> 2
       OR NOT EXISTS (SELECT 1 FROM sysml2.specialization_version sv
                      WHERE sv.project_id = proj AND sv.version_id = vs1 AND sv.specific IS NULL)
       OR NOT EXISTS (SELECT 1 FROM sysml2.subsetting_version ssv
                      WHERE ssv.project_id = proj AND ssv.version_id = vs1 AND ssv.subsetting_feature IS NULL)
       OR NOT EXISTS (SELECT 1 FROM sysml2.feature_version fv
                      WHERE fv.project_id = proj AND fv.version_id = vu1 AND fv.is_variable IS NULL) THEN
        RAISE EXCEPTION 'FAIL 29g: the subtype rows did not read back with exactly their stored values';
    END IF;
    RAISE NOTICE 'PASS 29g: each kind is stored with exactly the values it does not derive';
END;
$$;

----------------------------------------------------------------------------------------------
-- RANGE SCENARIO — resolve_commit_state_range pages through a commit's state: at every commit
-- of the history above (deletions, the merge, the sibling-timestamp tie, the checkpoint at c2
-- and the commits walking down to it), the concatenated ranges equal resolve_commit_state
-- ordered by identity, for every page size, both directions and kind restrictions — including
-- every registered kind, most absent from the project — and, over a scratch project large
-- enough for the planner to have a choice, each kind probe seeks its index.
----------------------------------------------------------------------------------------------

DO $$
DECLARE
    proj        constant uuid := '11111111-0000-0000-0000-000000000000';
    commit_row  record;
    page_size   int;
    descending  boolean;
    kind_index  int;
    kinds       smallint[];
    cursor_id   uuid;
    page        text[];
    collected   text[];
    expected    text[];
    mismatches  int[] := ARRAY[0, 0, 0];
    category    int;
    first_row   uuid;
    every_kind  smallint[] := ARRAY(SELECT ck.id FROM sysml2.class_kind ck);
BEGIN
    FOR commit_row IN SELECT c.id FROM sysml2.commit c WHERE c.project_id = proj LOOP
        FOREACH page_size IN ARRAY ARRAY[1, 2, 3, 100] LOOP
            FOREACH descending IN ARRAY ARRAY[false, true] LOOP
                FOR kind_index IN 0 .. 3 LOOP
                    kinds := CASE kind_index
                                 WHEN 0 THEN NULL
                                 WHEN 1 THEN ARRAY(SELECT ck.id FROM sysml2.class_kind ck
                                                   WHERE ck.name IN ('Package', 'OwningMembership'))
                                 WHEN 2 THEN ARRAY(SELECT ck.id FROM sysml2.class_kind ck
                                                   WHERE ck.name IN ('PartUsage', 'ProjectUsage', 'ExternalRelationship'))
                                 ELSE every_kind
                             END;

                    SELECT COALESCE(array_agg(r.identity_id || '/' || r.version_id || '/' || COALESCE(r.derived_id::text, '-')
                                              ORDER BY CASE WHEN descending THEN NULL ELSE r.identity_id END,
                                                       r.identity_id DESC), '{}')
                    INTO expected
                    FROM sysml2.resolve_commit_state(proj, commit_row.id) r
                    JOIN sysml2.data_identity di ON di.id = r.identity_id
                    WHERE kinds IS NULL OR di.class_kind = ANY (kinds);

                    collected := '{}';
                    cursor_id := NULL;

                    LOOP
                        SELECT COALESCE(array_agg(x.identity_id || '/' || x.version_id || '/' || COALESCE(x.derived_id::text, '-')), '{}')
                        INTO page
                        FROM sysml2.resolve_commit_state_range(proj, commit_row.id, cursor_id, page_size, kinds, descending) x;

                        EXIT WHEN cardinality(page) = 0;

                        IF cardinality(page) > page_size THEN
                            RAISE EXCEPTION 'FAIL 30: a range of commit % returned % rows for a limit of %',
                                commit_row.id, cardinality(page), page_size;
                        END IF;

                        collected := collected || page;
                        cursor_id := split_part(page[cardinality(page)], '/', 1)::uuid;
                    END LOOP;

                    category := CASE WHEN kinds IS NOT NULL THEN 3 WHEN descending THEN 2 ELSE 1 END;

                    IF collected IS DISTINCT FROM expected THEN
                        mismatches[category] := mismatches[category] + 1;
                    END IF;
                END LOOP;
            END LOOP;
        END LOOP;
    END LOOP;

    IF mismatches[1] <> 0 THEN
        RAISE EXCEPTION 'FAIL 30a: % ascending range reads differ from resolve_commit_state', mismatches[1];
    END IF;
    RAISE NOTICE 'PASS 30a: ascending ranges concatenate to resolve_commit_state at every commit';

    IF mismatches[2] <> 0 THEN
        RAISE EXCEPTION 'FAIL 30b: % descending range reads differ from resolve_commit_state', mismatches[2];
    END IF;
    RAISE NOTICE 'PASS 30b: descending ranges concatenate to resolve_commit_state at every commit';

    IF mismatches[3] <> 0 THEN
        RAISE EXCEPTION 'FAIL 30c: % kind-restricted range reads differ from resolve_commit_state', mismatches[3];
    END IF;
    RAISE NOTICE 'PASS 30c: kind-restricted ranges, every registered kind included, return exactly the resolved identities of those kinds';

    SELECT r.identity_id INTO first_row
    FROM sysml2.resolve_commit_state(proj, 'c2222222-0000-0000-0000-000000000000') r
    ORDER BY r.identity_id
    LIMIT 1;

    IF EXISTS (SELECT 1 FROM sysml2.resolve_commit_state_range(proj, 'c2222222-0000-0000-0000-000000000000', NULL, 0, NULL))
       OR EXISTS (SELECT 1 FROM sysml2.resolve_commit_state_range(proj, 'c2222222-0000-0000-0000-000000000000', NULL, 10, '{}'))
       OR EXISTS (SELECT 1 FROM sysml2.resolve_commit_state_range(proj, 'cfffffff-0000-0000-0000-000000000000', NULL, 10, NULL))
       OR EXISTS (SELECT 1 FROM sysml2.resolve_commit_state_range(proj, 'c2222222-0000-0000-0000-000000000000', first_row, 10, NULL, true))
       OR (SELECT x.identity_id FROM sysml2.resolve_commit_state_range(proj, 'c2222222-0000-0000-0000-000000000000', NULL, 1, NULL) x)
          IS DISTINCT FROM first_row THEN
        RAISE EXCEPTION 'FAIL 30d: a zero limit, an empty kind set, an unknown commit or a bound before the first identity returned rows';
    END IF;
    RAISE NOTICE 'PASS 30d: zero limit, empty kind set, unknown commit and exhausted bound return no rows';
END;
$$;

DO $$
DECLARE
    scratch       constant uuid := '30e00000-0000-0000-0000-000000000000';
    every_kind    smallint[] := ARRAY(SELECT ck.id FROM sysml2.class_kind ck);
    present_kinds smallint[] := ARRAY(SELECT ck.id FROM sysml2.class_kind ck WHERE NOT ck.is_abstract ORDER BY ck.id LIMIT 4);
    previous_mode text := current_setting('plan_cache_mode');
    cursor_id     uuid;
    plan_mode     text;
    descending    boolean;
    plan_line     text;
    plan_lines    text[];
BEGIN
    INSERT INTO sysml2.project (id, name) VALUES (scratch, 'range plan scratch');
    INSERT INTO sysml2.data_identity (id, project_id, class_kind)
    SELECT gen_random_uuid(), scratch, present_kinds[1 + n % cardinality(present_kinds)]
    FROM generate_series(1, 100000) n;
    ANALYZE sysml2.data_identity;

    SELECT di.id INTO cursor_id
    FROM sysml2.data_identity di
    WHERE di.project_id = scratch
    ORDER BY di.id
    OFFSET 50000
    LIMIT 1;

    EXECUTE 'PREPARE range_step (uuid, uuid, uuid, int, smallint[], boolean) AS '
         || 'SELECT * FROM sysml2.resolve_commit_state_range($1, $2, $3, $4, $5, $6)';

    FOREACH plan_mode IN ARRAY ARRAY['force_custom_plan', 'force_generic_plan'] LOOP
        PERFORM set_config('plan_cache_mode', plan_mode, true);

        FOREACH descending IN ARRAY ARRAY[false, true] LOOP
            plan_lines := '{}';

            FOR plan_line IN EXECUTE format('EXPLAIN (COSTS OFF) EXECUTE range_step(%L, %L, %L, 1000, %L, %L)',
                                            scratch, gen_random_uuid(), cursor_id, every_kind, descending) LOOP
                plan_lines := plan_lines || plan_line;
            END LOOP;

            IF NOT EXISTS (SELECT 1 FROM unnest(plan_lines) l
                           WHERE l LIKE '%using ix_data_identity_project_kind_id on data_identity %')
               OR EXISTS (SELECT 1 FROM unnest(plan_lines) l
                          WHERE l LIKE '% on data_identity %'
                            AND l NOT LIKE '%using ix_data_identity_project_kind_id on data_identity %') THEN
                RAISE EXCEPTION 'FAIL 30e: a kind probe (%, descending = %) reads data_identity other than through ix_data_identity_project_kind_id: %',
                    plan_mode, descending, array_to_string(plan_lines, chr(10));
            END IF;
        END LOOP;
    END LOOP;

    EXECUTE 'DEALLOCATE range_step';
    PERFORM set_config('plan_cache_mode', previous_mode, true);
    DELETE FROM sysml2.data_identity WHERE project_id = scratch;
    DELETE FROM sysml2.project WHERE id = scratch;
    ANALYZE sysml2.data_identity;
    RAISE NOTICE 'PASS 30e: over 100,000 identities, each kind probe seeks ix_data_identity_project_kind_id, in a custom and a generic plan';
END;
$$;
