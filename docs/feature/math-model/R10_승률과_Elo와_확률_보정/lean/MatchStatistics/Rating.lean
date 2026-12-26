import MatchStatistics.Expected

namespace MatchStatistics

/-- The most that one game can move a rating. -/
def kFactor : Rat := 8

structure Ratings where
  first : Rat
  second : Rat

/-- `outcome` is the result for the first side. -/
structure Game where
  before : Ratings
  outcome : Outcome

def Game.gap (g : Game) : Rat := g.before.second - g.before.first

/-- The expected score of the first side for which its rating changes by `change`. -/
def Game.impliedExpected (g : Game) (change : Rat) : Rat := g.outcome.score - change / kFactor

/-- The first side gains `kFactor * (score - expected)` and the second side loses the same. -/
def IsUpdate (g : Game) (out : Ratings) : Prop :=
  NearExpected g.gap (tolerance / kFactor) (g.impliedExpected (out.first - g.before.first)) ∧
    NearExpected g.gap (tolerance / kFactor) (g.impliedExpected (g.before.second - out.second))

instance (g : Game) (out : Ratings) : Decidable (IsUpdate g out) := by unfold IsUpdate; infer_instance

def update (g : Game) : Ratings :=
  let change := kFactor * (g.outcome.score - expectedAt g.gap)
  ⟨g.before.first + change, g.before.second - change⟩

theorem div_kFactor (x : Rat) : kFactor * (x / kFactor) = x := by
  unfold kFactor
  have : (8 : Rat) * 8⁻¹ = 1 := by decide +kernel
  rw [Rat.div_def]
  grind

/-- The model keeps the sum of the two ratings. -/
theorem update_sum (g : Game) : (update g).first + (update g).second = g.before.first + g.before.second := by
  unfold update; grind

/-- An accepted result keeps the sum up to two tolerances. -/
theorem IsUpdate.sum {g : Game} {out : Ratings} (h : IsUpdate g out) :
    out.first + out.second - (g.before.first + g.before.second) ≤ 2 * tolerance ∧
      g.before.first + g.before.second - (out.first + out.second) ≤ 2 * tolerance := by
  have a := h.1.close h.2
  have b := h.2.close h.1
  unfold Game.impliedExpected at a b
  have t := div_kFactor tolerance
  have u := div_kFactor (out.first - g.before.first)
  have v := div_kFactor (g.before.second - out.second)
  unfold kFactor at *
  constructor <;> grind

/-- The model raises a first side that wins and lowers the second side. -/
theorem update_win (g : Game) (h : g.outcome = .win) :
    g.before.first < (update g).first ∧ (update g).second < g.before.second := by
  have e := (expectedAt_near g.gap tolerance (by decide +kernel)).2.2
  have k : 0 < kFactor * (1 - expectedAt g.gap) := Rat.mul_pos (by decide) (by grind)
  simp only [update, h, Outcome.score]
  constructor <;> grind

/-- The model never raises a first side that loses. A change that is too small for the grid is left out. -/
theorem update_loss (g : Game) (h : g.outcome = .loss) :
    (update g).first ≤ g.before.first ∧ g.before.second ≤ (update g).second := by
  have e := (expectedAt_near g.gap tolerance (by decide +kernel)).2.1
  have k : 0 ≤ kFactor * expectedAt g.gap := Rat.mul_nonneg (by decide) e
  simp only [update, h, Outcome.score]
  constructor <;> grind

/-- An accepted result lowers the winner or raises the loser by less than the tolerance. -/
theorem IsUpdate.win {g : Game} {out : Ratings} (h : IsUpdate g out) (w : g.outcome = .win) :
    g.before.first - tolerance < out.first ∧ out.second < g.before.second + tolerance := by
  have key {x : Rat} (n : NearExpected g.gap (tolerance / kFactor) x) : x < 1 + tolerance / kFactor := by
    by_cases c : x - tolerance / kFactor < 1
    · grind
    · exact absurd (n.1.mono (x := 1) (by grind)) (not_upToExpected_one _)
  have a := key h.1
  have b := key h.2
  simp only [Game.impliedExpected, w, Outcome.score] at a b
  have t := div_kFactor tolerance
  have u := div_kFactor (out.first - g.before.first)
  have v := div_kFactor (g.before.second - out.second)
  unfold kFactor at *
  constructor <;> grind

theorem IsUpdate.loss {g : Game} {out : Ratings} (h : IsUpdate g out) (l : g.outcome = .loss) :
    out.first < g.before.first + tolerance ∧ g.before.second - tolerance < out.second := by
  have key {x : Rat} (n : NearExpected g.gap (tolerance / kFactor) x) : 0 < x + tolerance / kFactor := by
    by_cases c : 0 < x + tolerance / kFactor
    · exact c
    · have := n.2
      unfold FromExpected at this
      grind
  have a := key h.1
  have b := key h.2
  simp only [Game.impliedExpected, l, Outcome.score] at a b
  have t := div_kFactor tolerance
  have u := div_kFactor (out.first - g.before.first)
  have v := div_kFactor (g.before.second - out.second)
  unfold kFactor at *
  constructor <;> grind

end MatchStatistics

open MatchStatistics in
theorem «R10-R5» : ∀ g : Game, IsUpdate g (update g) := by
  intro g
  have e : ∀ c : Rat, g.impliedExpected (kFactor * (g.outcome.score - c)) = c := by
    intro c
    have := div_kFactor (kFactor * (g.outcome.score - c))
    unfold Game.impliedExpected
    unfold kFactor at *
    grind
  have n := (expectedAt_near g.gap (tolerance / kFactor) (by decide +kernel)).1
  have a : (update g).first - g.before.first = kFactor * (g.outcome.score - expectedAt g.gap) := by unfold update; grind
  have b : g.before.second - (update g).second = kFactor * (g.outcome.score - expectedAt g.gap) := by unfold update; grind
  unfold IsUpdate
  rw [a, b, e]
  exact ⟨n, n⟩
