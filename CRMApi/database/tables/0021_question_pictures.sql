-- 0021 Pictures the platform keeps itself: a question may show a picture the API serves, not only one from an https address.
--
-- On an existing database run ONLY this file (as pariksha_migrator). No routine changes and no row changes: every link that was
-- allowed still is. It does not depend on 0020.

-- /papers/<folder>/<32 hex characters>.webp, relative to the address of the API. PictureLinks.cs has the same rule.
alter table questions drop constraint ck_questions_figure;
alter table questions add constraint ck_questions_figure check (
    (figure_url is null and figure_alt is null and figure_caption is null)
    or ((figure_url ~ '^https://' or figure_url ~ '^/papers/[a-z0-9][a-z0-9-]{0,59}/[0-9a-f]{32}\.webp$')
        and length(btrim(coalesce(figure_alt, ''))) > 0));
