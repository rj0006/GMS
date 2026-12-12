# GMS + client app: execution plan

Written 12 Dec 2026. Plan only; nothing here is built yet.

## 1. Short answer

Build on this repo. The gym web software and the API stay here (ASP.NET Core 10 + PostgreSQL). The client app is one Flutter app (Android + iOS) that calls the same API. Work in 5 phases; the first useful release (gym web complete + client app with check-in, plan expiry, measurements and reminders) is Phase 1 + Phase 2.

## 2. What the repo already has

- **Stack:** ASP.NET Core 10 MVC + Razor, PostgreSQL + Dapper (no EF), Bootstrap 5 + jQuery, deploy via GitHub workflow to Azure.
- **Base (from TransportGuru):** multi-tenant (one tenant = one gym) with row-level security, audit trigger on every table, error log with reference code.
- **Login:** cookie for browser, JWT + refresh token for mobile, lockout, rate limits, gym self-registration at `/register`.
- **Users, Roles, permissions:** View/Add/Edit/Delete/Export/Print per module, per-user overrides.
- **Gym modules:** Gym Setup, Plans, Members (add with plan + first payment, renew, dues, history), Payments, Attendance (member check-in), Dashboard, email reminders before plan expiry.
- **Gap:** a member is only a row inside one gym: no login, no app account, no goals, no workout or diet data. Staff have no attendance. No equipment list. No sales/leads.

## 3. OPEN DECISION: client account design (needs owner's OK)

Proposal: a client is a **person**, not a gym row. The same person can leave one gym and join another and keep their history.

- New global table `client` (mobile number login, no `tenant_id`).
- Existing `member` row gets a `client_id` link. Gym adds a member by mobile number; when that person logs in to the app with the same number, they are linked automatically. Or the client scans the gym's join QR.
- Personal data (measurements, workout logs, diet logs, water) belongs to the client. The gym and its trainer see it only while the client is an active member and has allowed it.
- Gym data (membership, payments, attendance, assigned plans) stays per tenant as today.
- This changes auth and existing tables, so it is not started until the owner agrees.

## 4. Modules

### Gym web software (this repo)

| Module | What it does | Status |
|---|---|---|
| Roles | Default roles on registration: Owner, Manager, Front desk, Trainer, Sales | Roles exist; add default seed |
| Staff | Staff profile on top of `app_user`: designation, salary type, shift, joining date | New |
| Staff attendance | Check-in/out from phone with gym QR or location check; monthly sheet; late marks | New |
| Members | Existing + assign trainer, goal, link to app client, invite to app | Extend |
| Leads (sales) | Enquiry, follow-up date, trial visit, convert to member in one click; conversion per sales person | New |
| Equipment | Gym's equipment list from a common catalogue (+ count, working / under repair) | New |
| Workout plans | Templates; trainer assigns or edits plan per member; sees member logs | New |
| Diet plans | Templates; trainer assigns; sees member compliance | New |
| Subscriptions | Plans, renew, dues, reminders; later online payment | Exists |
| Dashboard | Add: staff present today, leads due, members absent 7+ days | Extend |

### Client mobile app (Flutter, new repo `gms-app`)

| Module | What it does |
|---|---|
| Login | Mobile number + OTP. Onboarding: age, height, weight, waist, goal (fat loss / muscle gain / strength / general fitness), level, days per week, food type (veg / egg / non-veg), dislikes |
| My gym | Join gym (QR / auto link), plan and expiry, dues, renew request, QR check-in, gym notices |
| Workout | Today's session from the plan, exercises only from the gym's equipment, log sets x reps x weight, rest timer, history, PRs, volume chart |
| Diet | Daily kcal and protein target, meal plan, quick log ("ate as planned" or change items), Indian food list |
| Water | Daily target, one-tap glass log |
| Measurements | Weekly weight, tape measures on fixed dates, charts |
| Reminders | Water, meals, supplements, workout time, measurement day, plan expiry. Local notifications + server push for gym/trainer messages |
| Progress | Weekly summary: workouts done, protein average, weight and waist trend |

## 5. Data model outline (new tables)

**Global (no tenant):**
- `client` (mobile, name, gender, birth_date, height_cm, food_type, goal, level, days_per_week)
- `client_device` (push token), `client_refresh_token`
- `equipment_type` (catalogue), `exercise` (name, muscle group, video, cues) + `exercise_equipment`
- `food` (name, serving, kcal, protein, carbs, fat, food type)
- `client_measurement`, `client_water_log`, `client_reminder`
- `client_workout_log` -> `client_set_log` (exercise, set no, reps, weight)
- `client_meal_log` -> `client_meal_item`
- `client_gym_consent` (which gym can see which data)

**Per gym (tenant rules as today: RLS, audit, composite keys):**
- `member.client_id`, `member.trainer_id`, `member.goal` (new columns)
- `staff_profile`, `staff_shift`, `staff_attendance` (check_in, check_out, method QR/GPS/manual)
- `gym_equipment` (equipment_type_id, count, status)
- `lead` (name, mobile, source, status, follow_up_on, assigned_to) + `lead_activity`
- `workout_template` -> `template_day` -> `template_exercise` (sets, reps range, rest); `member_workout_plan`
- `diet_template` -> `diet_meal` -> `diet_meal_item`; `member_diet_plan`
- `gym_notice`

**Plan generator (rule based, no AI in MVP):** goal + level + days per week picks a split (Full body / Upper-Lower / PPL). Each slot (for example "vertical pull") picks an exercise whose equipment the gym has; trainer can swap any exercise. Diet target: BMR (Mifflin) x activity, minus 300-500 kcal for fat loss or plus 200-300 for muscle gain; protein 1.6-2 g per kg.

## 6. Phases

**Phase 1: Gym web complete** (about 2-3 weeks)
- Default roles, staff profile, staff attendance (QR + manual)
- Equipment catalogue + gym equipment list
- Leads with follow-ups and convert to member
- Trainer assigned to member

**Phase 2: Client app core (MVP)** (about 4-5 weeks)
- `client` account, OTP login, link to member, client API (`/api/client/...`)
- Onboarding with health screening and risk level (section 9), my gym, QR check-in, expiry and dues
- Measurements + charts, water, local reminders
- Play Store internal testing, then a few members of one real gym

**Phase 3: Workout** (about 3-4 weeks)
- Exercise library (about 150 exercises), templates, auto plan from gym equipment
- Trainer web screen to assign/edit plans
- Workout logging, history, PRs, progress
- Exercise safety rules from injuries; trainer approval for yellow/red clients

**Phase 4: Diet** (about 3 weeks)
- Indian food list (about 200 items), kcal/protein targets, diet templates, meal log, meal reminders, diet rules for health conditions and allergies

**Phase 5: Later**
- Online payment (UPI gateway), renew from app
- Push notices from gym, trainer notes
- AI help: plan suggestions, food photo estimate
- WhatsApp/SMS reminders, staff salary from attendance, PT packages, sales commission
- Branches, platform admin panel, billing of gyms
- Free tier for people without a gym

## 7. Tech stack

| Part | Choice | Why |
|---|---|---|
| Gym web + API | ASP.NET Core 10, Dapper, PostgreSQL (this repo) | Already built, multi-tenant, JWT ready |
| Client app | Flutter | One code for Android + iOS; already planned |
| Push | Firebase Cloud Messaging | Free, both platforms |
| Local reminders | `flutter_local_notifications` | Works offline, no cost |
| OTP | Indian SMS provider (DLT registration needed) | Users expect mobile OTP |
| Images/videos | Azure Blob Storage | App already deploys to Azure |
| Offline in app | SQLite in the app, sync when online | Gyms often have weak network |

## 8. Order of work

1. Agree on the client account design (section 3).
2. Phase 1 scripts + screens: roles seed -> staff + staff attendance -> equipment -> leads -> trainer on member.
3. Client tables + client auth (OTP) + client API base, with RLS for client data.
4. Flutter skeleton: login, onboarding, my gym, check-in.
5. Measurements, water, reminders -> first release to one gym.
6. Exercise library + equipment mapping + plan generator -> trainer screen -> workout logging.
7. Food list + diet targets + diet plans -> meal logging.
8. Phase 5 items one by one, as the first gyms ask.

## 9. Health screening and safety

**Onboarding screening (PAR-Q style, in the app):**
- Conditions checklist: BP, diabetes, thyroid, heart, asthma, PCOD, pregnancy, kidney, cholesterol.
- Injuries: lower back, knee, shoulder, neck, wrist; old or current.
- Medicines, food allergies, any restriction given by a doctor.

**Auto risk level:**
- **Green:** normal auto plan.
- **Yellow** (for example knee pain, controlled BP): auto plan with safety rules + alert to the trainer.
- **Red** (heart issue, pregnancy, current injury, uncontrolled BP or sugar): auto plan off, app shows "doctor clearance needed", trainer makes the plan by hand.

**Rule engine:**
- Exercise tags (knee load, back load, overhead, high impact) are used to swap or remove exercises for a client's injuries.
- Diet rules: diabetes = low GI foods and carbs spread through the day; BP = low salt; kidney = protein cap as per doctor; thyroid / PCOD = notes for the trainer; allergens removed from food choices.

**Trainer side:** dashboard flags yellow and red clients; trainer approves the plan and adds notes before the client sees it.

**Consent and safety:** "not medical advice" note, clear consent, health data visible to the gym only with the client's permission (DPDP), and a "has your health changed?" reminder every 3 months.

**Tables:** `client_health_profile` (risk level, doctor clearance, last reviewed), `client_condition`, `client_injury` (part, old/current), `client_allergy`; `exercise_tag`; `diet_rule`.

**Phasing:** screening and risk level in Phase 2; exercise and diet rules in Phase 3-4.

## 10. Risks

- **Health data privacy:** DPDP Act needs clear consent; client must agree before a gym sees their data, and be able to delete their account.
- **Medical safety:** show that plans are general guidance; ask about injuries and health issues in onboarding.
- **Content work:** exercise and food lists take real time to build and check.
- **App stores:** developer accounts, privacy policy page, review time.
- **Scope:** ship to one real gym before Phase 4-5.
