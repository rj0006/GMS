# GMS + Client App: plan (Hinglish)

English version: `Docs/execution-plan.md`. Dono me same plan hai. Koi change ho to dono file update karni hai.

## 1. Seedhi baat

Isi repo (gms) par aage banayenge. Gym ka web software aur API yahin rahega (ASP.NET Core 10 + PostgreSQL). Client ke liye ek Flutter app banega (Android + iOS dono), jo isi API se baat karega. Kaam 5 phase me hoga. Pehla kaam ka release = Phase 1 + Phase 2.

## 2. Repo me abhi kya bana hua hai

- Har gym ka data alag (multi-tenant), database level par lock (RLS), har table par audit.
- Login: browser ke liye cookie, mobile ke liye JWT (app ke liye pehle se ready). Gym khud register kar sakta hai.
- Users, Roles, permissions (har module par View/Add/Edit/Delete/Export/Print).
- Gym Setup, Plans, Members (ek hi form me plan + pehla payment), renew, dues, Payments, member attendance, Dashboard, expiry se pehle email reminder.
- **Kya nahi hai:** member ka apna app login, goal, workout/diet data. Staff attendance nahi. Equipment list nahi. Sales/leads nahi.

## 3. ABHI DECIDE KARNA HAI: client ka account

Sujhav: client ek **insaan** hai, sirf gym ki ek row nahi. Wo gym badle to bhi uski history (weight, measurement, logs) saath rahe.

- Naya global table `client` (mobile number se login, isme `tenant_id` nahi).
- Purane `member` table me `client_id` judega. Gym mobile number se member add karega; wahi banda app me usi number se login karega to apne aap jud jayega. Ya gym ka QR scan karke jud jayega.
- Personal data (measurement, workout log, diet log, paani) client ka hai. Gym/trainer tabhi dekh payenge jab client active member ho aur usne permission di ho.
- Gym ka data (membership, payment, attendance, plan) pehle jaisa gym ke andar hi rahega.
- Isme login aur purane tables badlenge, isliye RJ ke OK ke bina shuru nahi hoga.

## 4. Modules

### Gym web software (isi repo me)

| Module | Kya karega | Status |
|---|---|---|
| Roles | Naye gym par default roles: Owner, Manager, Front desk, Trainer, Sales | Roles hain, default daalne hain |
| Staff | Staff ki details: designation, salary type, shift, joining date | Naya |
| Staff attendance | Phone se check-in/out, gym ka QR ya location se; mahine ki sheet; late mark | Naya |
| Members | Purana + trainer assign, goal, app se link, app invite | Badhana |
| Leads (sales) | Enquiry, follow-up date, trial, ek click me member banana; sales person ka conversion | Naya |
| Equipment | Common list se gym ki machines chunna (+ ginti, chalu / kharab) | Naya |
| Workout plans | Template; trainer member ko plan de ya badle; member ke logs dekhe | Naya |
| Diet plans | Template; trainer assign kare; member ne kitna follow kiya dekhe | Naya |
| Subscriptions | Plan, renew, dues, reminder; baad me online payment | Bana hua |
| Dashboard | Aaj staff present, aaj ke follow-up, 7+ din se na aane wale members | Badhana |

### Client mobile app (Flutter, naya repo `gms-app`)

| Module | Kya karega |
|---|---|
| Login | Mobile + OTP. Shuru me: age, height, weight, waist, goal (fat loss / muscle gain / strength / general fitness), level, hafte me kitne din, khana (veg / egg / non-veg), kya nahi khana |
| Mera gym | Gym se judna (QR / auto), plan aur expiry, dues, renew request, QR se check-in, gym ke notice |
| Workout | Aaj ka session (jaise PPL A/B), sirf gym me maujood machines ke exercise, sets x reps x weight log, rest timer, history, PR, progress chart |
| Diet | Roz ka kcal aur protein target, meal plan, jaldi log ("plan jaisa khaya" ya badlo), Indian food list |
| Paani | Roz ka target, ek tap me glass log |
| Measurements | Hafte me weight, fixed date par tape (jaise 4 aur 18 tareekh), chart |
| Reminders | Paani, khana, supplement, gym time, measurement din, plan expiry. Phone ke local notification + server se push (gym/trainer message) |
| Progress | Hafte ki summary: kitne workout, protein average, weight aur waist ka trend |

## 5. Data model (naye tables)

**Global (gym se bahar):** `client`, `client_device` (push token), `client_refresh_token`, `equipment_type` (machines ki common list), `exercise` + `exercise_equipment` (kaunsi exercise ke liye kaunsi machine), `food` (kcal, protein, carbs, fat, veg/egg/non-veg), `client_measurement`, `client_water_log`, `client_reminder`, `client_workout_log` -> `client_set_log`, `client_meal_log` -> `client_meal_item`, `client_gym_consent` (kaunsa gym kya dekh sakta hai).

**Har gym ke andar (purane rules: RLS, audit, composite keys):** `member` me naye column `client_id`, `trainer_id`, `goal`; `staff_profile`, `staff_shift`, `staff_attendance`; `gym_equipment`; `lead` + `lead_activity`; `workout_template` -> `template_day` -> `template_exercise`, `member_workout_plan`; `diet_template` -> `diet_meal` -> `diet_meal_item`, `member_diet_plan`; `gym_notice`.

**Plan apne aap kaise banega (MVP me AI nahi, rules se):** goal + level + hafte ke din se split chuna jayega (Full body / Upper-Lower / PPL). Har slot (jaise "vertical pull") ke liye wo exercise aayegi jiski machine gym me hai. Trainer koi bhi exercise badal sakta hai. Diet target: BMR (Mifflin) x activity; fat loss me 300-500 kcal kam, muscle gain me 200-300 zyada; protein 1.6-2 g per kg.

## 6. Phases

**Phase 1: Gym web pura** (lagbhag 2-3 hafte) - default roles, staff + staff attendance (QR + manual), equipment, leads, member ko trainer.

**Phase 2: Client app MVP** (lagbhag 4-5 hafte) - `client` account, OTP login, member se link, client API (`/api/client/...`), onboarding + health screening aur risk level (section 9), mera gym, QR check-in, expiry/dues, measurements + chart, paani, local reminders. Pehle Play Store internal testing, fir ek real gym ke kuch members.

**Phase 3: Workout** (lagbhag 3-4 hafte) - lagbhag 150 exercise ki library, templates, gym ki machines se auto plan, trainer ki web screen, app me workout log, history, PR, injury ke hisaab se exercise rules, yellow/red client ke liye trainer approval.

**Phase 4: Diet** (lagbhag 3 hafte) - lagbhag 200 Indian food items, kcal/protein target, diet template, meal log, meal reminder, bimari aur allergy ke hisaab se diet rules.

**Phase 5: Baad me** - online payment (UPI), app se renew, gym ke push notice, trainer notes, AI (plan suggestion, thali photo se estimate), WhatsApp/SMS, attendance se salary, PT package, sales commission, branches, platform admin, gyms se billing, bina gym wale users ke liye free version.

## 7. Tech stack

| Hissa | Kya use karenge | Kyun |
|---|---|---|
| Gym web + API | ASP.NET Core 10, Dapper, PostgreSQL (yahi repo) | Bana hua hai, JWT ready |
| Client app | Flutter | Ek code se Android + iOS |
| Push | Firebase Cloud Messaging | Free |
| Local reminder | `flutter_local_notifications` | Bina internet chalta hai, free |
| OTP | Indian SMS provider (DLT registration chahiye) | Log mobile OTP hi chahte hain |
| Photo/video | Azure Blob Storage | App pehle se Azure par hai |
| Offline | App me SQLite, net aane par sync | Gym me network kamzor hota hai |

## 8. Kaam ka order

1. Client account (section 3) par RJ ka OK.
2. Phase 1: roles seed -> staff + staff attendance -> equipment -> leads -> member par trainer.
3. Client tables + OTP login + client API, client data ke liye RLS.
4. Flutter ka dhancha: login, onboarding + health screening aur risk level (section 9), mera gym, check-in.
5. Measurements, paani, reminders -> ek gym me pehla release.
6. Exercise library + machine mapping + plan generator -> trainer screen -> workout log.
7. Food list + diet target + diet plan -> meal log.
8. Phase 5 ke kaam ek ek karke, jo gym maange.

## 9. Health screening aur safety

**Onboarding screening (PAR-Q jaisa, app me):**
- Bimari checklist: BP, diabetes, thyroid, heart, asthma, PCOD, pregnancy, kidney, cholesterol.
- Injury: lower back, knee, shoulder, neck, wrist; purani ya abhi ki.
- Dawai, food allergy, doctor ne koi rok lagayi ho to wo.

**Apne aap risk level:**
- **Green:** normal auto plan.
- **Yellow** (jaise knee pain, control me BP): auto plan safety rules ke saath + trainer ko alert.
- **Red** (heart problem, pregnancy, abhi ki injury, control se bahar BP ya sugar): auto plan band, app me "doctor clearance chahiye", trainer haath se plan banayega.

**Rule engine:**
- Exercise par tags (knee load, back load, overhead, high impact) se injury ke hisaab se exercise badli ya hatayi jayegi.
- Diet rules: diabetes = low GI khana aur carbs din bhar me baant ke; BP = kam namak; kidney = doctor ke hisaab se protein ki limit; thyroid / PCOD = trainer ke liye note; allergy wala khana list se hatega.

**Trainer side:** dashboard par yellow aur red client flag honge; client ko plan dikhne se pehle trainer approve karega aur note daalega.

**Consent aur safety:** "ye medical advice nahi hai" note, saaf consent, health data gym ko sirf client ki permission se dikhega (DPDP), aur har 3 mahine "health me koi badlav?" reminder.

**Tables:** `client_health_profile` (risk level, doctor clearance, last review), `client_condition`, `client_injury` (body part, purani/abhi), `client_allergy`; `exercise_tag`; `diet_rule`.

**Phase:** screening aur risk level Phase 2 me; exercise aur diet rules Phase 3-4 me.

## 10. Dhyan rakhne wali baatein

- **Health data privacy:** DPDP Act ke hisaab se saaf consent; client ki marzi ke bina gym data na dekhe; client apna account delete kar sake.
- **Safety:** batana ki plan general guidance hai; onboarding me injury/bimari poochna.
- **Content ka kaam:** exercise aur food list banane aur check karne me time lagega.
- **App store:** developer account, privacy policy page, review ka time.
- **Scope chhota rakho:** Phase 4-5 se pehle ek real gym me chala ke dekho.
