# CONTEXT: wib ("Who is Better")

## Domain Overview

**wib** is a gamified household chore and domestic habit tracker designed to fairly distribute chores, maintain home freshness, and foster domestic harmony through friendly competition and a custom reward economy.

---

## Ubiquitous Language & Glossary

### 1. Identity & Household
* **Household**: The single shared domestic context representing the home.
* **Member**: A person residing in the household who completes chores, earns points, and redeems rewards. Dynamically provisioned upon first authentication.
* **Auth0 Identity**: The external authentication provider supplying the JWT Bearer token with claims (`sub`, `name`, `email`, `picture`).

### 2. Chores & Cadence
* **Chore**: A domestic task or maintenance activity.
  * *Recurring Chore*: Has a defined `CadenceDays` interval.
  * *Unscheduled Chore*: Has no schedule (`CadenceDays = null`); lives in the backlog for ad-hoc execution.
* **Backlog**: The household's list of active (non-archived) chores on the Chores tab, in *Backlog order* (below). Members narrow it with a text search, tag chips and the *Cadence Filter*; these combine (text AND any selected tag AND cadence bucket) and persist in the URL. Filters never change the order.
* **Cadence**: A floating interval (in days) representing how often a chore should be performed relative to its last completion date ("days since last done"), rather than fixed calendar slots.
  * *Cadence Presets*: Standard floating intervals supported in the UI: Daily (1 day), Weekly (7 days), Monthly (30 days), Quarterly (90 days / "Co 3 mies."), Semi-annually (180 days), and Annually (365 days). Custom day values are also supported.
  * *Cadence Filter*: A backlog filter with one chip per preset, plus "Bez terminu" for unscheduled chores; only one can be active at a time. Each preset covers a range of days, from above the previous preset up to and including its own value: 1, 2–7, 8–30, 31–90, 91–180, 181+. So a 14-day chore matches "Co miesiąc".
* **Freshness / Urgency Ratio**: The quotient $\text{Ratio} = \frac{\text{Days Since Last Done}}{\text{CadenceDays}}$:
  * Calculated in whole calendar days elapsed in the `Europe/Warsaw` timezone: $\text{Days Since Last Done} = \max(0, \text{Today}_{\text{Warsaw}} - \text{ReferenceDate}_{\text{Warsaw}})$.
  * When a chore has never been completed (`LastCompletedAt == null`), `ReferenceDate` defaults to `CreatedAt`.
  * **Fresh** ($0\% \le \text{Ratio} < 80\%$): Recently done, no attention needed (Green).
  * **Due Soon** ($80\% \le \text{Ratio} \le 100\%$): Approaching or on the due date (Yellow). The due day itself (Ratio = 100%) is not late.
  * **Overdue** ($100\% < \text{Ratio} < 130\%$): Past expected cadence (Orange). The first day past due is always Overdue, even when Ratio ≥ 130% (short cadences, e.g. a daily chore on day 2).
  * **Neglected** ($\text{Ratio} \ge 130\%$ and at least 2 days past due): Significantly overdue; highest priority (Red).
  * *Backlog order*: by urgency band (Neglected → Overdue → Due Soon → Fresh → Unscheduled), then by Ratio within a band.
  * *Unscheduled Chore*: Has no cadence (`CadenceDays = null`); urgency is `Unscheduled` with no numerical ratio.
* **Chore Completion**: An immutable record created when a member marks a chore done. Captures `CompletedAt` (UTC), `PointsAwarded` (the chore's points plus any *On-time Bonus*), `CompletedByMemberId`, and references the completed `ChoreId`. Also snapshots its **Completion Outcome**: `DaysSincePrevious` and `UrgencyAtCompletion`.
  * *Daily lock*: once a chore is marked done, its 1-tap "Zrobione!" button stays locked for the rest of that `Europe/Warsaw` calendar day. The locked button shows the points awarded ("+2 pkt") while the browser that recorded the completion still knows them; otherwise (after a reload, or for a completion made elsewhere) it just says "Zrobione". This is enforced in the UI only; the API accepts repeats by design — abuse is visible to the household in the scoreboard activity stream, and social accountability is the guard.
  * *Same-day repeat*: the deliberate escape hatch from the Daily lock. While a chore is locked, its card menu offers "Zrobione ponownie", which records another completion after a confirmation dialog. Any member can do it, and it earns the chore's full points like any other completion (never the *On-time Bonus*, since a repeat is always "Przed czasem"). Its Completion Outcome is judged normally, so with `DaysSincePrevious = 0` it lands as "Przed czasem" and counts toward the on-time share.
* **Completion Outcome**: How timely a completion was, judged at the moment it happened with the same Freshness math as the backlog (see ADR 0005). The reference date is the chore's previous completion, or `CreatedAt` for the first one, and the cadence is the one in force at that moment. The outcome is stored and never recomputed.
  * Outcome labels: Fresh → "Przed czasem", Due Soon → "W terminie", Overdue → "Z opóźnieniem", Neglected → "Mocno spóźnione". A chore without a cadence gets `Unscheduled` and no label.
  * *On time* ("na czas"): Przed czasem + W terminie. The on-time share is taken over judged completions only; completions made while the chore had no cadence (`Unscheduled`) count neither for nor against it, though they still count toward the total.
* **Completion History**: A read-only, per-chore view of its Chore Completions, opened from "Historia" in the chore card menu. It lists completions newest first, grouped by `Europe/Warsaw` month, showing date, member, points, gap since the previous completion, and outcome. Its summary covers all time: total, outcome counts, on-time share, and how completions split between members (counts only — no per-member performance).
* **Chore Removal** ("Usuń" in the card menu): takes a chore off the backlog. What happens depends on its history (see [ADR 0002](docs/adr/0002-gamification-and-chore-lifecycle.md)):
  * *Archived Chore*: a chore removed after at least one completion. It stays in the database, hidden from the backlog, Completion History and editing, so its completions, the Chore Review and members' points stay intact. It cannot be restored.
  * A chore that was never completed is deleted outright, along with any of its tags that no other chore (active or archived) uses.
* **Tag**: A multi-label category attached to chores for filtering (e.g. `kuchnia`, `sprzątanie`, `ogród`, `konserwacja`).

### 3. Gamification & Economy
* **On-time Bonus**: +1 point on top of a chore's own points for a completion whose Completion Outcome is "W terminie" (Due Soon). "Przed czasem", late and unscheduled completions earn the chore's points only. So a 1-point chore done on time earns 2, and a 5-point one earns 6. The API reports what a completion right now would earn as `PointsIfDoneNow`, which the UI uses for the optimistic wallet update. The activity stream marks bonus completions "w terminie" so the extra point is explained. Completions recorded before the bonus existed keep their points.
* **Earned Points (XP)**: Cumulative points awarded upon chore completion. Drives scoreboard rankings, monthly competitions, and streaks. **Never decreases** when purchasing rewards.
* **Wallet Balance**: Spendable currency held by a member. Minted upon chore completion and burned when purchasing vouchers.
* **Monthly Race ("Kto jest lepszy?")**: The primary competition cycle. Tracks points earned during the current calendar month, resetting on the 1st of each month at 00:00 `Europe/Warsaw` time.
* **Work Share Ratio**: The proportional percentage of monthly points earned by each member in the current period, visualized as a segmented progress bar.
* **Chore Review** ("Przegląd obowiązków"): A household-wide, per-chore review of the selected month on the Scoreboard tab (see [ADR 0009](docs/adr/0009-chore-review-quality-score.md)). It names no members. Chores scoring ≥ 75% are listed under "Dobra robota" (shown first) and the rest under "Do poprawy"; each list shows 5 with "Pokaż wszystkie" to expand. Clicking a chore opens its Completion History; archived chores are listed but not clickable. For the current month it is marked "w toku".
  * *Quality Score*: $\frac{\text{on time}}{\text{judged} + \text{currently bad}}$ over the chore's completions in the month. "Currently bad" is 1 when the chore is Overdue or Neglected at the cut-off (end of month, or now for the current month), judged with its current cadence; it is never set for archived chores. A chore with nothing to judge (denominator 0) has no score and is listed nowhere.
* **Reward Item**: A catalog item in the in-app store representing a favor, treat, or privilege (e.g. "Masaż", "Wyjście solo", "Kupno książki") with a designated point cost and optional available quantity (supports single-claim or batch perks; automatically deactivates when inventory is exhausted).
  * *Catalog order*: most expensive first (point cost descending), then by title.
* **Voucher**: An instance of a purchased reward owned by a member in their wallet, preserving title and point cost snapshots from the time of purchase. Marked redeemed with a completion timestamp (`RedeemedAt`) once fulfilled.

### 4. Integrations
* **TRMNL Display**: A read-only, household-wide view of wib rendered on the home's TRMNL e-ink device (quadrant layout). Shows the Monthly Race standings and up to 10 scheduled chores in backlog order (Neglected, Overdue and Due Soon first, Fresh filling the rest; never Unscheduled); when nothing is due, its footer says "wszystko ogarnięte". It has no member identity of its own: TRMNL polls the regular API as an Auth0 OAuth client (see [ADR 0004](docs/adr/0004-trmnl-display-via-oauth.md)).

---

## Boundaries & Non-Goals

* **No Financial Settlements**: Points cannot be converted to real money within the app; fulfillment is interpersonal.
* **No Inter-Member Transfers**: Points cannot be traded or gifted between members' spendable balances.
* **No Complex Calendar Scheduling**: No recurring calendar recurrence rules (e.g., RRULE / every 2nd Tuesday of the month). Everything operates on floating cadence since last completion.
* **Code in English, UI in Polish**: All entities, database tables, APIs, tests, and documentation are written in English. All client-facing UI labels and error messages are presented in Polish.
