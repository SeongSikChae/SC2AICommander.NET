import MatchStatistics.Basic

namespace MatchStatistics

/-- Half points, so that they stay whole: a win counts two and a draw one. -/
def Record.points (r : Record) : Nat := 2 * r.wins + r.draws

/-- `value` times the number of games is the number of wins with each draw as half a win. -/
def IsRate (r : Record) : Option Rat → Prop
  | none => r.games = 0
  | some value =>
    0 < r.games ∧
      value * r.games - (r.wins + (r.draws : Rat) / 2) ≤ tolerance * r.games ∧
      (r.wins + (r.draws : Rat) / 2) - value * r.games ≤ tolerance * r.games

instance (r : Record) (out : Option Rat) : Decidable (IsRate r out) := by
  cases out <;> unfold IsRate <;> infer_instance

def Record.rate (r : Record) : Rat := (r.points : Rat) / (2 * r.games)

def rate (r : Record) : Option Rat := if r.games = 0 then none else some r.rate

theorem Record.rate_mul (r : Record) (h : 0 < r.games) : r.rate * r.games = r.wins + (r.draws : Rat) / 2 := by
  have g : (0 : Rat) < r.games := Rat.natCast_pos.mpr h
  have e : ((r.points : Nat) : Rat) = 2 * r.wins + r.draws := by simp [Record.points, Rat.natCast_add, Rat.natCast_mul]
  have i := Rat.inv_mul_cancel (2 * (r.games : Rat)) (by grind)
  unfold Record.rate
  rw [e, Rat.div_def]
  grind

theorem Record.rate_range (r : Record) (h : 0 < r.games) : 0 ≤ r.rate ∧ r.rate ≤ 1 := by
  have g : (0 : Rat) < r.games := Rat.natCast_pos.mpr h
  have m := r.rate_mul h
  have w : (0 : Rat) ≤ r.wins := Rat.natCast_nonneg
  have d : (0 : Rat) ≤ r.draws := Rat.natCast_nonneg
  have l : (0 : Rat) ≤ r.losses := Rat.natCast_nonneg
  have s : (r.games : Rat) = r.wins + r.draws + r.losses := by simp [Record.games, Rat.natCast_add]
  constructor
  · exact Rat.le_of_mul_le_mul_right (c := r.games) (by grind) g
  · exact Rat.le_of_mul_le_mul_right (c := r.games) (by grind) g

theorem Record.rate_swap (r : Record) (h : 0 < r.games) : r.swap.rate = 1 - r.rate := by
  have g : (0 : Rat) < r.games := Rat.natCast_pos.mpr h
  have a := r.rate_mul h
  have b := r.swap.rate_mul (by rw [Record.swap_games]; exact h)
  rw [Record.swap_games] at b
  simp only [Record.swap] at b
  have s : (r.games : Rat) = r.wins + r.draws + r.losses := by simp [Record.games, Rat.natCast_add]
  have k : r.swap.rate * r.games = (1 - r.rate) * r.games := by simp only [Record.swap] at *; grind
  have u := Rat.le_of_mul_le_mul_right (a := r.swap.rate) (b := 1 - r.rate) (by grind) g
  have v := Rat.le_of_mul_le_mul_right (a := 1 - r.rate) (b := r.swap.rate) (by grind) g
  exact Rat.le_antisymm u v

/-- Counting the games from the other side turns every accepted rate into one minus it. -/
theorem isRate_swap (r : Record) (value : Rat) : IsRate r.swap (some (1 - value)) ↔ IsRate r (some value) := by
  have s : (r.games : Rat) = r.wins + r.draws + r.losses := by simp [Record.games, Rat.natCast_add]
  simp only [IsRate, Record.swap_games]
  simp only [Record.swap]
  constructor <;> intro ⟨a, b, c⟩ <;> exact ⟨a, by grind, by grind⟩

end MatchStatistics

theorem «R10-R1» : ∀ r : MatchStatistics.Record, MatchStatistics.IsRate r (MatchStatistics.rate r) := by
  intro r
  unfold MatchStatistics.rate
  split
  · assumption
  · have h : 0 < r.games := by omega
    have g : (0 : Rat) ≤ r.games := Rat.natCast_nonneg
    have t := Rat.mul_nonneg MatchStatistics.tolerance_nonneg g
    refine ⟨h, ?_, ?_⟩ <;> rw [r.rate_mul h] <;> grind
