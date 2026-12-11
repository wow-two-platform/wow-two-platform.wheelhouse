-- ============================================================
-- 037-wod-rename — the GitHub repository names and GHCR image paths the inventory stores move to the WoD names
-- (wow-two/wow-two.<repo> -> wod-hq/wod-hq.<repo>, wow-two-<group>/wow-two-<group>.<repo> -> wod-<group>/wod-<group>.<repo>).
-- Covers products.repository, the release source's image paths in products.release, each further repository and image in
-- products.components, and the cached product_manifests.repository. Left alone on purpose: deployment history rows (what
-- ran, under the name it ran), vault namespaces, server names and the lowercase wow2 slugs. 007-inventory still names the
-- old Wheelhouse repository: the migrator checksums applied scripts, so this one renames the row it inserted. Expands only
-- (decision 65). Idempotent: once renamed, no old name is left to match.
-- ============================================================

UPDATE products
SET repository = replace(replace(repository, 'wow-two/wow-two.', 'wod-hq/wod-hq.'), 'wow-two-', 'wod-')
WHERE repository LIKE '%wow-two%';

UPDATE products
SET release = replace(replace(release::text, 'wow-two/wow-two.', 'wod-hq/wod-hq.'), 'wow-two-', 'wod-')::jsonb
WHERE release IS NOT NULL AND release::text LIKE '%wow-two%';

UPDATE products
SET components = replace(replace(components::text, 'wow-two/wow-two.', 'wod-hq/wod-hq.'), 'wow-two-', 'wod-')::jsonb
WHERE components::text LIKE '%wow-two%';

UPDATE product_manifests
SET repository = replace(replace(repository, 'wow-two/wow-two.', 'wod-hq/wod-hq.'), 'wow-two-', 'wod-')
WHERE repository LIKE '%wow-two%';
