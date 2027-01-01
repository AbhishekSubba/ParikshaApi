-- 0023 An Admin can add a card to the pricing page. Until now the application could only change the three that 0022 made.
--
-- On an existing database run ONLY this file (as pariksha_migrator) after 0022, then 03_routines.sql, before the new API starts.
-- It changes no row. A card still cannot be deleted: it is switched off.

set app.platform = 'on';

grant insert on pricing_plans to pariksha_app;
