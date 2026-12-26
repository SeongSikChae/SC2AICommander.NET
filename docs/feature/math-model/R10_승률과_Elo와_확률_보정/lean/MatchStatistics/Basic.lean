namespace MatchStatistics

/-- 2^-30. How far a computed number may be from the exact one. -/
def tolerance : Rat := 1 / 1073741824

theorem tolerance_nonneg : 0 ≤ tolerance := by decide +kernel

/-- The result of a game for one side. -/
inductive Outcome where
  | win | draw | loss
deriving DecidableEq

def Outcome.score : Outcome → Rat
  | .win => 1
  | .draw => 1 / 2
  | .loss => 0

theorem Outcome.score_range (o : Outcome) : 0 ≤ o.score ∧ o.score ≤ 1 := by
  cases o <;> simp only [Outcome.score] <;> constructor <;> decide +kernel

structure Record where
  wins : Nat
  draws : Nat
  losses : Nat

def Record.games (r : Record) : Nat := r.wins + r.draws + r.losses

/-- The same games as the opponent counts them. -/
def Record.swap (r : Record) : Record := ⟨r.losses, r.draws, r.wins⟩

theorem Record.swap_games (r : Record) : r.swap.games = r.games := by
  simp only [Record.swap, Record.games]; omega

theorem pow_mono {x y : Rat} (h0 : 0 ≤ x) (h : x ≤ y) (n : Nat) : x ^ n ≤ y ^ n := by
  induction n with
  | zero => simp
  | succ n ih =>
    rw [Rat.pow_succ, Rat.pow_succ]
    exact Rat.le_trans (Rat.mul_le_mul_of_nonneg_right ih h0)
      (Rat.mul_le_mul_of_nonneg_left h (Rat.pow_nonneg (Rat.le_trans h0 h)))

/-- The last index from `low` on and before `high` where `holds` is still true, by halving. -/
def lastTrue (holds : Nat → Bool) (low : Nat) : Nat → Nat
  | high =>
    if low + 1 < high then
      let middle := (low + high) / 2
      if holds middle then lastTrue holds middle high else lastTrue holds low middle
    else low
termination_by high => high - low
decreasing_by all_goals omega

theorem lastTrue_spec (holds : Nat → Bool) (low high : Nat) (ordered : low < high) (first : holds low = true)
    (last : holds high = false) :
    holds (lastTrue holds low high) = true ∧ holds (lastTrue holds low high + 1) = false ∧
      lastTrue holds low high < high := by
  fun_induction lastTrue holds low high
  all_goals first
    | (rename_i ih; have := ih (by omega) (by assumption) (by assumption); exact ⟨this.1, this.2.1, by omega⟩)
    | (rename_i ih; have := ih (by omega) (by assumption) (by simp_all); exact ⟨this.1, this.2.1, by omega⟩)
    | (rename_i l a c h
       have e : a = l + 1 := by omega
       exact ⟨first, e ▸ last, by omega⟩)

/-- Numbers from 0 to 1 are searched in steps of 2^-40. -/
def gridSize : Nat := 1099511627776

def gridValue (k : Nat) : Rat := (k : Rat) / 1099511627776

theorem gridValue_zero : gridValue 0 = 0 := by decide +kernel

theorem gridValue_end : gridValue gridSize = 1 := by decide +kernel

theorem gridValue_succ (k : Nat) : gridValue (k + 1) = gridValue k + 1 / 1099511627776 := by
  unfold gridValue
  rw [Rat.natCast_add]
  simp only [Rat.div_def, Rat.add_mul]
  grind

theorem gridValue_nonneg (k : Nat) : 0 ≤ gridValue k := by
  unfold gridValue
  have : (0 : Rat) ≤ k := Rat.natCast_nonneg
  rw [Rat.div_def]
  exact Rat.mul_nonneg this (by decide +kernel)

/-- The largest grid value that still satisfies a property that ends somewhere before 1. -/
def gridSearch (holds : Rat → Bool) : Rat := gridValue (lastTrue (fun k => holds (gridValue k)) 0 gridSize)

theorem gridSearch_spec (holds : Rat → Bool) (first : holds 0 = true) (last : holds 1 = false) :
    holds (gridSearch holds) = true ∧ holds (gridSearch holds + 1 / 1099511627776) = false ∧
      0 ≤ gridSearch holds ∧ gridSearch holds < 1 := by
  have h := lastTrue_spec (fun k => holds (gridValue k)) 0 gridSize (by decide)
    (by simpa only [gridValue_zero] using first) (by simpa only [gridValue_end] using last)
  refine ⟨h.1, by simpa only [gridValue_succ, gridSearch] using h.2.1, gridValue_nonneg _, ?_⟩
  have e := gridValue_end
  unfold gridSearch
  unfold gridValue at *
  have c : ((lastTrue (fun k => holds ((k : Rat) / 1099511627776)) 0 gridSize : Nat) : Rat) < (gridSize : Rat) :=
    Rat.natCast_lt_natCast.mpr h.2.2
  rw [← e]
  simp only [Rat.div_def]
  exact Rat.mul_lt_mul_of_pos_right c (by decide +kernel)

end MatchStatistics
