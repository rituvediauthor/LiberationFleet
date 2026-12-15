# Mutual aid system

Liberation Fleet coordinates crew mutual aid through **giving seasons**, **reception order**, **cycle caps**, **survival thresholds**, **emergency sacrifices**, and **Library of Things** contribution credit. This document reflects the current behavior of `MutualAidService` and related profile/gift surfaces.

## Seasons and cycles

- A crew’s **first** season starts when a **Start season** proposal is approved (requires at least three members marked ready to propose; on approval, participants are everyone ready or primed with `AutoJoinSeasonOnStart`). Later seasons start when the previous season’s cycles complete (rollover).
- Each season participant gets a **primary `SeasonCycle`** for the current season, plus provisional cycles for the next and following seasons.
- **In-need members** receive incomplete primaries that must be filled to the effective member/non-member cycle cap.
- **Non-needers** still get a primary cycle on season creation (and when joining mid-season), marked **complete from the start** so season accounting and unique primary indexes stay consistent. Opting back into need can reopen an under-cap primary.
- Season end promotes the next provisional queue, converts emergency sacrifices into the next season’s percent boost, and rebuilds provisional queues.

## Reception / giving order (`ReceptionEntryType`)

Entries in the giving order are typed as:

| API value | Enum | Meaning |
|-----------|------|---------|
| `survivalThreshold` | `SurvivalThreshold` | Monthly survival aid for `NeedsSurvivalAid` when the crew allows thresholds |
| `representative` | `Representative` | Active elected Representative term (unlimited need) |
| `cycle` | `Cycle` | Remaining primary/segment cycle need |
| `catchUp` | `CatchUp` | After a completed cycle, when the monthly snapshot shows the effective cap grew |

Use `ReceptionEntryTypeExtensions.ToApiValue` / `TryParseApiValue` instead of ad-hoc strings when adding server code.

## Priority score and sacrifices

Priority score:

```
(crewLifetime × emergency + membershipBonus + userLifetime + survival)
  × (peopleRepresented + disability + targetedMinorityGroups + 1)
  × (1 + PercentBonus/100)
```

- **Crew / user lifetime** are gift totals that count toward contribution (not estimated monthly giving), except on the **crew’s first giving season**:
  - `userLifetime = max(actualLifetime, EstimatedMonthlyContribution)`
  - `crewLifetime = sum over season contribution members of max(actual_i, estimate_i)`
  - After the crew has a prior season start date, estimates are ignored for priority.
- **Giving Season organizers** use a fixed score of **−1** (last among positive scores) for concentrated cycle order. Library of Things ranking uses the full formula without that demotion.
- Not-in-need members leave the active concentrated-aid queue; the formula score itself is unchanged.
- **Sacrifices this season** (`CrewMembership.EmergencySacrificesThisSeason`) increment when a member responds to emergencies.
- At season start/rollover those counts become **`CrewMembership.PercentBonus`** (+10% per sacrifice) and the counter resets.
- Profile shows both last-season and this-season sacrifice counts; the live priority score is shown prominently near the avatar.

In-season priority for LoT requests excludes active-season contributions when the requester is already in season (aligned with profile).

## Membership and capacity

- **Financial membership** uses a 3-month contribution average **including** Library of Things gifts and Sea Monster attacks on other crewmates’ monsters (plus honorary/role paths). Self-attacks on your own monsters do not count.
- Averages shown as “monthly contributions (3 mo)” for capacity / in-need floor / cycle caps are **excluding** LoT and Sea Monster attack gifts (`CountsTowardGivingCapacity = false`). Only Crew Support (planned monthly) gifts drive giving capacity.
- Cycle caps may be fixed or capacity-derived; emergency splits can segment a primary and create bound segment cycles.

## Survival thresholds and catch-up

- When enabled, monthly survival thresholds are created for members with `NeedsSurvivalAid`.
- Per-recipient amount is `Ceiling(monthlyGivingCapacity × SurvivalThresholdContributionPercent / 100 / recipientCount)`. The crew setting defaults to **50%** and can be changed in Giving Season settings (direct save or proposal when approval is required).
- Catch-up rows appear only after the crew’s monthly catch-up snapshot, and never for non-needers.

## Library of Things gifts

- Stock use / durable handoffs create verified peer gifts on the **Library of Things** platform.
- Those gifts store `Gift.LibraryItemTitle` so **gift history** can show the good/service name (the encrypted gift log still embeds the title in its message independently).

## Dev tools (`/api/dev/mutual-aid`)

Available when the server enables mutual-aid dev tools (Development or Docker):

| Action | Behavior |
|--------|----------|
| New Month | Creates the next month’s survival thresholds (and catch-up snapshot path via production helpers) |
| New Season | Forces production rollover (`TryEndSeasonAsync` with `force: true`) |
| Complete Cycles | Completes remaining incomplete cycles at cap, then attempts rollover |
| Recalculate Caps | Recomputes season member/non-member caps after membership changes |
| Reset Season | Clears season flags, catch-up snapshot fields, membership season state, **and all season cycles/thresholds** for the crew so a fresh Mark Ready does not collide with leftover primaries |

The client **dev toolbar** is horizontally scrollable so all actions remain reachable on narrow viewports.

## Staging donations

App donations (Stripe Checkout supporting hosting/development) are separate from crew mutual aid. On **staging** hostnames the donate page shows a warning that donations will not work there; use production to give.
