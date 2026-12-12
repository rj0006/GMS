# GMS (Gym Management System) — project instructions

GMS is a small, easy-to-use **multi-tenant SaaS Gym Management System**. It must work well on mobile, tablet and
desktop browsers, and later serve a Flutter app from the same API. Its base (login, tenant isolation, roles, menu,
design system) is taken from the TransportGuru project, so both projects stay alike. Read this file before coding.

## 1. Working agreement (strict, every session; the owner updates these over time)

1. **Comments:** almost none. Only when truly important, one line (`// ...`, `-- ...`). No XML doc tags, no banners.
2. **No repeated comments:** a comment is written once in the whole codebase.
3. **Language in code and on screen:** simple, formal Indian English only. No Hindi or Hinglish words in code, comments, UI text, messages or SQL.
4. **Chat:** English mixed with simple Hinglish is fine. Avoid difficult English words.
5. **Replies:** at most one question at a time; explanations 2–3 lines unless asked for more.
6. **Ask only when really needed**; otherwise decide sensibly and start coding. Ask first before changing existing tables or auth.
7. **Reuse:** any code used more than once becomes a reusable function.
8. **Few forms, few clicks:** no long forms and no screens where the user must go elsewhere to add data first. Related data is added in the same form (Add member also takes the plan and the first payment). Aim for the fewest forms and clicks.
9. **Validation:** required fields show a red box and a red * (no toast). `TG.validate` runs on every form submit.
10. **Dropdowns:** growing masters (members) use `TG.autoComplete(...)` with server search; short lists use a plain select.
11. **Date range:** every list and report starts with the last 30 days (`TG.dateRange`). Attendance starts with today.
12. **Control style:** all in `global.css` (same as TransportGuru).
13. **Release mode:** until the owner says the first real gym is live, changes are pushed straight to `main` (no local copy, no branches). After that: work on a branch, test on a local copy first, then merge.
14. **Smallest effective change.** Follow the existing style, naming and folder structure. Flag security, performance and data-integrity risks.

## 2. Tech stack (fixed)

- ASP.NET Core 10, MVC + Razor views, C#. PostgreSQL + Dapper + Npgsql. No EF Core. Parameterized SQL only.
- Frontend: Bootstrap 5.3 + Bootstrap Icons + jQuery + fetch(), no build step, libraries in `wwwroot/lib` (LibMan, `libman.json`).
- Password hashing: `PasswordHasher<T>` only. Deployment target: Linux behind a reverse proxy.

## 3. Database

- Scripts in `Gms/Database/Scripts/NNN_name.sql`, applied once each by `Gms/Database/run_scripts.sh` (also run by the GitHub workflow on every push to `main`). An applied script is never edited: changes go in a new script.
- snake_case names, `bigint GENERATED ALWAYS AS IDENTITY` keys, money `numeric(18,2)`, date-times `timestamptz` in UTC, pure dates `date`.
- Every tenant table has `tenant_id`, `created_by`, `created_at`, `modified_by`, `modified_at`, row-level security (`CALL apply_tenant_rls`) and the audit trigger (`CALL attach_audit`). Foreign keys between tenant tables are composite `(tenant_id, x_id)`.
- Two roles: the owner (runs scripts) and `gms_app` (the app; not owner, not superuser). The app refuses to start otherwise.
- Business errors from SQL: `RAISE EXCEPTION ... USING ERRCODE = 'P0001'` (shown to the user as a 400).
- `tenant_id` always comes from the signed-in user's claims, never from the request.

## 4. Structure

`Controllers/` (thin pages) · `Controllers/Api/` (all logic entry points, `ApiResponse<T>`) · `Data/` (repositories, Dapper SQL via `IDbSession`) · `Services/` (rules over several tables) · `Models/Dto`, `Models/Entities` · `Infrastructure/` (auth, filters) · `Views/` (page JS lives in the view) · `wwwroot/js/site.js`, `master.js` (shared helpers; add to them, never copy).

- Every list is server-side paged (`QueryPagedAsync`, sort columns whitelisted). Simple masters use `TG.master` (see Plans).
- Adding a screen = a new SQL script (module row + menu row) + `Modules.X` in `AppClaims.cs` + controllers + view.
- Errors: global exception filter writes `error_log` and returns a reference code. Never send `ex.Message` to the client.

## 5. What is built

- Login (cookie for the browser, JWT + refresh token for mobile), lockout, rate limits, registration of a new gym (`/register`), change password.
- Users, Roles and permissions (View/Add/Edit/Delete/Export/Print per module, per-user overrides).
- Gym Setup (name, contact details, logo shown in the top bar). Plans (name, days, price). Members (add with plan and first payment in one form, edit, renew, pay dues, history, check-in). Payments list (cancel). Attendance (one-box check-in, blocked when the plan has expired or the member already came today). Dashboard (active, expiring, check-ins, collection, dues). Email reminders: `ReminderWorker` checks every hour and mails members whose plan ends in 3 days or today (once each, from 9 am gym time, only when the plan is not renewed); needs the `Smtp` settings; each gym can switch it off in Gym Setup; log in `reminder_log`.
- Default roles for every gym (script 016): Owner (system role, all access), Manager, Front Desk, Trainer, Sales. Permissions come from `default_role_permission`; a new module adds its rows there and calls `apply_default_roles_to_all_gyms()`. A gym's own changes to a role are never overwritten.
- Staff (script 017): staff list (designation, shift, salary type, optional sign-in user) and Staff Attendance. Check-in and check-out by the gym QR code (a staff member scans it while signed in; the first scan is check-in, the next one check-out after 5 minutes) or by hand on the Day tab; Month tab shows P / L per day with totals. Late = more than 10 minutes after the shift start. The QR code can be replaced (old prints stop working). Day and Month lists show the whole roster and are not paged.
- Equipment (script 018): a shared catalogue of 57 common equipment types (`equipment_type`, same for all gyms, later used to match exercises) and each gym's own list (`gym_equipment`: total count, number under repair, one row per type).
- Leads (script 019): enquiry with source, sales person (defaults to the staff member of the signed-in user), next follow-up date and notes. Follow up saves a note, a status (contacted, trial visit with a date, or lost) and the next date; the history is kept. Make member adds the member, plan and first payment and marks the lead as joined in one transaction. A lead cannot use the mobile number of a member or of another open lead. "Follow-up due" shows every open lead whose date has come, at any age. "By sales person" shows leads, joined and conversion for the selected dates. The plan, discount, paid and mode fields are shared as `TG.planFields`.
- Trainer and goal on the member (script 020): chosen in the member form (trainers are active staff with the designation Trainer); the member list shows the trainer and can be filtered by trainer. Goals: fat loss, muscle gain, strength, general fitness.
- Dashboard cards (script 021 adds an index): staff present today and late, follow-ups due (opens Leads with the due filter), and the list "Not seen for 7 days" (active plan, last check-in 7 or more days ago, or never since joining 7 days ago). Each card has its own endpoint and shows only when the user can view that module.
- Client accounts for the app (script 022; API under `/api/client/...`, for JWT only): a client is a person with a mobile number, not a gym row. `client` has no `tenant_id`; its tables are isolated by `app.client_id` (`apply_client_rls`, set by `ClientDbSession` from the token). Sign-in is mobile + 6-digit code (`client_otp`: hashed, 5 minutes, 5 tries, 1 per 30 seconds, 3 per 15 minutes) with a rotating refresh token (`client_refresh_token`, reuse revokes all). OTP, refresh and cross-gym reads are only SECURITY DEFINER functions. Client tokens carry `Actor=client` and are refused by every staff endpoint (fallback policy); staff tokens are refused by client endpoints (`[Authorize(Policy = AppClaims.ClientPolicy)]`). `member.client_id` links a member to the client with the same mobile number (on first client sign-in, and by trigger when a member is added or the mobile changes). `DELETE /api/client/me` deletes the client and unlinks members. Code delivery: `Otp:Provider` `Email` sends to an email the gym holds for that number; `Log` writes the code to the server log (development only). An SMS provider is not connected yet.
- Client "my gyms" (script 023): `GET /api/client/gyms` lists the gyms where the client is a member (plan, end date, status, dues, trainer). `POST /api/client/gyms/check-in {code}` checks in with the gym QR code (same rules as the front desk). `POST /api/client/gyms/enquire {code}` sends a lead with the source APP. `PUT /api/client/gyms/{tenantId}/consent` lets a gym see the client's progress data (off by default). The gym QR code (Attendance page, "Gym QR code"; `company_profile.member_qr_token`, can be replaced) is a link `.../join?code=...`; the app sends the `code` value. All QR dialogs use `TG.qrDialog`.
- Client tracking (script 024): `/api/client/measurements` (one row per day, a second save on the same day fills only the values sent; weight and tape measures, body fat), `/api/client/water` (one tap adds a glass; target is 35 ml per kg of the latest weight, 2500 ml before any weight) and `/api/client/reminders` (kept on the server so a new phone gets the same list; the app schedules local notifications). Dates are India dates (`ClientClock`).
- Exercise library (script 025): 128 exercises (`exercise`: muscle group, movement slot, level, short cues, `video_url` empty for now) with the equipment each one needs (`exercise_equipment`: an exercise has options, an option is a set of equipment needed together, no option = bodyweight). `exercise_list(tenant, ...)` marks an exercise available when the gym has a working unit (count above the number under repair) of one full option; a gym with no equipment list gets everything as available. The cues are general guidance and need a trainer's review. `GET /api/client/exercises?tenantId=`.
- Workout plans (script 026; API only, no web screen yet): `workout_plan` is a template (no member) or one member's plan (one active plan per member; a new one archives the old), with days (`workout_plan_day`) and exercises (`workout_plan_exercise`: sets, reps range or seconds, rest). `WorkoutPlanGenerator` is rule based: goal + level + days per week choose the split (full body, upper/lower, push/pull/legs), each slot takes one exercise the gym has equipment for (beginners get the easiest first), sets and reps come from the goal, fat loss adds a steady cardio finisher, general fitness every other day. Staff (module Workout Plans, `/api/workout-plans`): templates, member plan, generate, edit (whole plan replaced), assign a template to a member, remove. Client (`/api/client/workout-plans`): list, read, and generate a plan for a gym they belong to from their own profile. Plans are general guidance; a trainer should review them.
- Workout logs (script 027): `POST /api/client/workouts` saves a whole session in one call (sets with reps, weight or seconds; a `clientRef` makes a retry safe), plus list, detail, delete. `/api/client/progress`: last sessions of an exercise (for "last time"), personal records (best weight and Epley estimated 1RM) and weekly volume. `GET /api/members/{id}/progress` (Workout Plans, view) gives a gym the latest workouts and measurements of a member only when the member agreed to share (`gym_member_progress` checks the link, the active member and the consent).
- Food list and targets (script 028): 88 common Indian foods with kcal, protein, carbs and fat per serving (`food`; VEG suits everyone, EGG adds egg dishes, NONVEG only non-veg eaters; values are estimates and need a dietitian's review). `GET /api/client/foods?search&category&diet`. `GET /api/client/diet/targets` works out calories and macros: Mifflin-St Jeor with an activity factor from training days, minus 400 kcal for fat loss (not below 1200 for women, 1350 other, 1500 men), plus 250 for muscle gain; protein 2.0 / 1.8 / 1.8 / 1.6 g per kg by goal; fat 25 percent of calories (at least 0.6 g per kg); the rest carbs (`DietCalculator`).
- Diet plans (script 029; API only, no web screen yet): same structure as workout plans: `diet_plan` (template or one member's plan, with calorie and protein targets), `diet_meal`, `diet_meal_item` (food and servings). `DietPlanGenerator` builds five meals (breakfast, mid-morning, lunch, evening snack, dinner) from foods that suit the food type and skip the person's dislikes, adjusts portions to the targets (calories within about 5 to 8 percent, protein at least 90 percent; whey fills a protein gap), egg white for lean egg protein in fat loss. Staff (module Diet Plans, `/api/diet-plans`): targets preview, templates, member plan, generate (weight and height are entered by the trainer; gender, age and goal come from the member), edit, assign, remove, food search. Client (`/api/client/diet-plans`): list, read, generate for a gym they belong to from their profile and latest weight. Plans are general guidance; a dietitian or trainer should review them.

## 6. Not built yet (ideas, ask the owner before starting)

SMS reminders, editable reminder text · member photo · classes · lockers · freeze or pause a plan · printable receipts · reports and CSV export · branches · platform admin panel (`/admin`) · email verification on registration.
