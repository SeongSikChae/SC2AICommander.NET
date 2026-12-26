import MatchStatistics.Rate

namespace MatchStatistics

structure Interval where
  lower : Rat
  upper : Rat

/-- 1.96 squared. -/
def zSquared : Rat := 2401 / 625

/-- At a true rate of `x`, the observed rate `s` of `n` games is `z` standard deviations away when this is zero,
farther away when it is positive and closer when it is negative. -/
def excess (n : Nat) (s x : Rat) : Rat := n * ((s - x) * (s - x)) - zSquared * (x * (1 - x))

/-- `x` is not above the lower limit. The limit is below `s` unless `s` is zero. -/
def UpToLower (n : Nat) (s x : Rat) : Prop := (x < s ∨ x ≤ 0) ∧ 0 ≤ excess n s x

/-- `x` is not below the lower limit. -/
def FromLower (n : Nat) (s x : Rat) : Prop := s ≤ x ∨ excess n s x ≤ 0

/-- `x` is not below the upper limit. The limit is above `s` unless `s` is one. -/
def FromUpper (n : Nat) (s x : Rat) : Prop := (s < x ∨ 1 ≤ x) ∧ 0 ≤ excess n s x

/-- `x` is not above the upper limit. -/
def UpToUpper (n : Nat) (s x : Rat) : Prop := x ≤ s ∨ excess n s x ≤ 0

/-- Both limits are square roots, so an accepted number is one that has the limit within `tolerance`. -/
def IsInterval (r : Record) : Option Interval → Prop
  | none => r.games = 0
  | some i =>
    0 < r.games ∧
      (UpToLower r.games r.rate (i.lower - tolerance) ∧ FromLower r.games r.rate (i.lower + tolerance)) ∧
      (UpToUpper r.games r.rate (i.upper - tolerance) ∧ FromUpper r.games r.rate (i.upper + tolerance))

instance (n : Nat) (s x : Rat) : Decidable (UpToLower n s x) := by unfold UpToLower; infer_instance
instance (n : Nat) (s x : Rat) : Decidable (FromLower n s x) := by unfold FromLower; infer_instance
instance (n : Nat) (s x : Rat) : Decidable (FromUpper n s x) := by unfold FromUpper; infer_instance
instance (n : Nat) (s x : Rat) : Decidable (UpToUpper n s x) := by unfold UpToUpper; infer_instance

instance (r : Record) (out : Option Interval) : Decidable (IsInterval r out) := by
  cases out <;> unfold IsInterval <;> infer_instance

/-- The lower limit, rounded down to the grid. -/
def lowerLimit (n : Nat) (s : Rat) : Rat := gridSearch fun x => decide (UpToLower n s x)

def interval (r : Record) : Option Interval :=
  if r.games = 0 then none
  else some ⟨lowerLimit r.games r.rate, 1 - lowerLimit r.games (1 - r.rate)⟩

theorem excess_mirror (n : Nat) (s x : Rat) : excess n (1 - s) (1 - x) = excess n s x := by
  unfold excess; grind

theorem fromUpper_mirror (n : Nat) (s x : Rat) : FromUpper n s x ↔ UpToLower n (1 - s) (1 - x) := by
  unfold FromUpper UpToLower
  rw [excess_mirror]
  constructor <;> intro ⟨a, b⟩ <;> exact ⟨by grind, b⟩

theorem upToUpper_mirror (n : Nat) (s x : Rat) : UpToUpper n s x ↔ FromLower n (1 - s) (1 - x) := by
  unfold UpToUpper FromLower
  rw [excess_mirror]
  constructor <;> intro h <;> grind

theorem UpToLower.mono {n : Nat} {s x y : Rat} (h0 : 0 ≤ s) (h1 : s ≤ 1) (h : UpToLower n s y) (hxy : x ≤ y) :
    UpToLower n s x := by
  obtain ⟨ha, hb⟩ := h
  have hn : (0 : Rat) ≤ n := Rat.natCast_nonneg
  have hz : (0 : Rat) ≤ zSquared := by decide +kernel
  by_cases hx : x ≤ 0
  · refine ⟨.inr hx, ?_⟩
    have a : 0 ≤ (n : Rat) * ((s - x) * (s - x)) := Rat.mul_nonneg hn (Rat.mul_nonneg (by grind) (by grind))
    have b : 0 ≤ zSquared * (-x * (1 - x)) := Rat.mul_nonneg hz (Rat.mul_nonneg (by grind) (by grind))
    unfold excess; grind
  · have hys : y < s := by grind
    refine ⟨.inl (by grind), ?_⟩
    have key : (s - x) * excess n s y ≤ (s - y) * excess n s x := by
      have c : 0 ≤ zSquared * ((y - x) * (s * (1 - s))) :=
        Rat.mul_nonneg hz (Rat.mul_nonneg (by grind) (Rat.mul_nonneg h0 (by grind)))
      have e : 0 ≤ ((n : Rat) + zSquared) * ((s - x) * ((y - x) * (s - y))) :=
        Rat.mul_nonneg (by grind) (Rat.mul_nonneg (by grind) (Rat.mul_nonneg (by grind) (by grind)))
      unfold excess; grind
    have p : 0 ≤ (s - x) * excess n s y := Rat.mul_nonneg (by grind) hb
    exact Rat.le_of_mul_le_mul_left (c := s - y) (by grind) (by grind)

theorem FromLower.of_not {n : Nat} {s x y : Rat} (h0 : 0 ≤ s) (h1 : s ≤ 1) (h : ¬ UpToLower n s x) (hxy : x ≤ y) :
    FromLower n s y := by
  by_cases hs : s ≤ y
  · exact .inl hs
  · right
    have hn : ¬ UpToLower n s y := fun g => h (g.mono h0 h1 hxy)
    unfold UpToLower at hn
    grind

/-- Nothing is on both sides of the lower limit, except the limit. -/
theorem UpToLower.le {n : Nat} {s x y : Rat} (h0 : 0 ≤ s) (h1 : s ≤ 1) (hx : UpToLower n s x) (hy : FromLower n s y) :
    x ≤ y := by
  have hz : (0 : Rat) < zSquared := by decide +kernel
  have hn : (0 : Rat) ≤ n := Rat.natCast_nonneg
  by_cases l : x ≤ y
  · exact l
  · exfalso
    obtain ⟨a, b⟩ := hx
    have c : excess n s y ≤ 0 := by rcases hy with h | h <;> grind
    by_cases ny : y < 0
    · have e : 0 ≤ (n : Rat) * ((s - y) * (s - y)) := Rat.mul_nonneg hn (Rat.mul_nonneg (by grind) (by grind))
      have f : 0 < zSquared * (-y * (1 - y)) := Rat.mul_pos hz (Rat.mul_pos (by grind) (by grind))
      unfold excess at c; grind
    · have k1 : 0 ≤ zSquared * ((x - y) * (s * (1 - s))) :=
        Rat.mul_nonneg (by grind) (Rat.mul_nonneg (by grind) (Rat.mul_nonneg h0 (by grind)))
      have k2 : 0 < ((n : Rat) + zSquared) * ((s - y) * ((x - y) * (s - x))) :=
        Rat.mul_pos (by grind) (Rat.mul_pos (by grind) (Rat.mul_pos (by grind) (by grind)))
      have k3 : (s - y) * excess n s x < (s - x) * excess n s y := by unfold excess; grind
      have k4 := Rat.mul_nonneg (a := s - y) (by grind) b
      have k5 : 0 ≤ (s - x) * -excess n s y := Rat.mul_nonneg (by grind) (by grind)
      grind

theorem FromLower.mono {n : Nat} {s x y : Rat} (h0 : 0 ≤ s) (h1 : s ≤ 1) (h : FromLower n s x) (hxy : x ≤ y) :
    FromLower n s y := by
  by_cases u : UpToLower n s y
  · have : x = y := Rat.le_antisymm hxy (u.le h0 h1 h)
    exact this ▸ h
  · exact .of_not h0 h1 u Rat.le_refl

theorem lowerLimit_spec (n : Nat) (s : Rat) (h0 : 0 ≤ s) (h1 : s ≤ 1) :
    UpToLower n s (lowerLimit n s) ∧ FromLower n s (lowerLimit n s + 1 / 1099511627776) ∧ 0 ≤ lowerLimit n s := by
  have first : UpToLower n s 0 := by
    refine ⟨.inr (by grind), ?_⟩
    have a : 0 ≤ (n : Rat) * (s * s) := Rat.mul_nonneg Rat.natCast_nonneg (Rat.mul_nonneg h0 h0)
    unfold excess; grind
  have last : ¬ UpToLower n s 1 := by unfold UpToLower; grind
  have h := gridSearch_spec (fun x => decide (UpToLower n s x)) (decide_eq_true first) (decide_eq_false last)
  exact ⟨of_decide_eq_true h.1, .of_not h0 h1 (of_decide_eq_false h.2.1) Rat.le_refl, h.2.2.1⟩

theorem lowerLimit_le (n : Nat) (s : Rat) (h0 : 0 ≤ s) (h1 : s ≤ 1) : lowerLimit n s ≤ s := by
  have h := (lowerLimit_spec n s h0 h1).1.1
  grind

/-- The interval of the model lies within 0 and 1 and contains the rate. -/
theorem interval_bounds (r : Record) (i : Interval) (h : interval r = some i) :
    0 ≤ i.lower ∧ i.lower ≤ r.rate ∧ r.rate ≤ i.upper ∧ i.upper ≤ 1 := by
  unfold interval at h
  split at h
  · contradiction
  · obtain ⟨a, b⟩ := r.rate_range (by omega)
    cases h
    have c := lowerLimit_spec r.games r.rate a b
    have d := lowerLimit_le r.games r.rate a b
    have e := lowerLimit_spec r.games (1 - r.rate) (by grind) (by grind)
    have f := lowerLimit_le r.games (1 - r.rate) (by grind) (by grind)
    exact ⟨c.2.2, d, by grind, by grind⟩

/-- An accepted interval misses the rate by the tolerance at most. -/
theorem IsInterval.contains {r : Record} {i : Interval} (h : IsInterval r (some i)) :
    i.lower ≤ r.rate + tolerance ∧ r.rate - tolerance ≤ i.upper := by
  obtain ⟨g, a, b⟩ := h
  have c := r.rate_range g
  have d := a.1.1
  have e := b.2.1
  constructor <;> grind

/-- Two accepted intervals differ by two tolerances at most in each limit. -/
theorem IsInterval.close {r : Record} {i j : Interval} (hi : IsInterval r (some i)) (hj : IsInterval r (some j)) :
    i.lower - j.lower ≤ 2 * tolerance ∧ i.upper - j.upper ≤ 2 * tolerance := by
  obtain ⟨g, a, b⟩ := hi
  obtain ⟨_, c, d⟩ := hj
  have e := r.rate_range g
  have f := a.1.le e.1 e.2 c.2
  have k := ((fromUpper_mirror _ _ _).mp d.2).le (by grind) (by grind) ((upToUpper_mirror _ _ _).mp b.1)
  constructor <;> grind

end MatchStatistics

open MatchStatistics in
theorem «R10-R2» : ∀ r : Record, IsInterval r (interval r) := by
  intro r
  unfold interval
  split
  · assumption
  · have g : 0 < r.games := by omega
    obtain ⟨a, b⟩ := r.rate_range g
    have t := tolerance_nonneg
    have w : (1 : Rat) / 1099511627776 ≤ tolerance := by decide +kernel
    obtain ⟨c, d, _⟩ := lowerLimit_spec r.games r.rate a b
    obtain ⟨e, f, _⟩ := lowerLimit_spec r.games (1 - r.rate) (by grind) (by grind)
    refine ⟨g, ⟨c.mono a b (by grind), d.mono a b (by grind)⟩, ?_, ?_⟩
    · rw [upToUpper_mirror]
      exact f.mono (by grind) (by grind) (by grind)
    · rw [fromUpper_mirror]
      exact e.mono (by grind) (by grind) (by grind)
