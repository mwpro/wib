import { Urgency, type FreshnessUrgency, type JudgedOutcome } from '../types/chore'

/** Polish labels for a Completion Outcome; shared by the completion history and the activity stream. */
export const OUTCOME_LABELS: Record<JudgedOutcome, string> = {
  [Urgency.Fresh]: 'Przed czasem',
  [Urgency.DueSoon]: 'W terminie',
  [Urgency.Overdue]: 'Z opóźnieniem',
  [Urgency.Neglected]: 'Mocno spóźnione',
}

/** Whether a completion was judged against a cadence; unscheduled ones have no outcome. */
export function isJudged(urgency: FreshnessUrgency): urgency is JudgedOutcome {
  return urgency !== Urgency.Unscheduled
}

/** Whether a completion earned the On-time Bonus. The amount is the API's; this only marks it in the UI. */
export function earnedOnTimeBonus(urgencyAtCompletion: FreshnessUrgency): boolean {
  return urgencyAtCompletion === Urgency.DueSoon
}
