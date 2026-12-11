-- Reverse 037-wod-rename — the old wow-two names back in the same four columns (products.repository, products.release,
-- products.components, product_manifests.repository). Dev/test recovery only: a name that was already wod-* before the
-- rename comes back as wow-two-* too, so a database that holds one is not restored exactly. Idempotent.
UPDATE products
SET repository = replace(replace(repository, 'wod-hq/wod-hq.', 'wow-two/wow-two.'), 'wod-', 'wow-two-')
WHERE repository LIKE '%wod-%';

UPDATE products
SET release = replace(replace(release::text, 'wod-hq/wod-hq.', 'wow-two/wow-two.'), 'wod-', 'wow-two-')::jsonb
WHERE release IS NOT NULL AND release::text LIKE '%wod-%';

UPDATE products
SET components = replace(replace(components::text, 'wod-hq/wod-hq.', 'wow-two/wow-two.'), 'wod-', 'wow-two-')::jsonb
WHERE components::text LIKE '%wod-%';

UPDATE product_manifests
SET repository = replace(replace(repository, 'wod-hq/wod-hq.', 'wow-two/wow-two.'), 'wod-', 'wow-two-')
WHERE repository LIKE '%wod-%';
