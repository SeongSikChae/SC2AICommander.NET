import MatchStatistics.Rate
import MatchStatistics.Splits

namespace MatchStatistics

structure Comparison where
  first : Record
  second : Record

inductive Leader where
  | first | second | undecided
deriving DecidableEq

structure Verdict where
  pValue : Rat
  leader : Leader

/-- The points of every game of both records together. -/
def Comparison.pool (c : Comparison) : List Nat :=
  List.replicate (c.first.wins + c.second.wins) 2 ++
    (List.replicate (c.first.draws + c.second.draws) 1 ++ List.replicate (c.first.losses + c.second.losses) 0)

/-- The difference of the two rates if the first side had `points` of all points, times twice the product of the
two numbers of games. -/
def Comparison.distance (c : Comparison) (points : Nat) : Nat :=
  ((points : Int) * c.second.games - ((c.first.points + c.second.points : Nat) - (points : Int)) * c.first.games).natAbs

def Comparison.asFar (c : Comparison) (points : Nat) : Bool :=
  decide (c.distance c.first.points ≤ c.distance points)

/-- The ways to deal all games to the two sides again, each with as many games as before. -/
def Comparison.splits (c : Comparison) : Nat := ways c.pool c.first.games fun _ => true

/-- The ways that leave the rates at least as far apart as they are. -/
def Comparison.farSplits (c : Comparison) : Nat := ways c.pool c.first.games c.asFar

def significance : Rat := 1 / 20

/-- `far` of `all` ways are as far apart. Up to the tolerance around `significance` both a leader and
`undecided` are accepted. -/
def Accepts (c : Comparison) (far all : Nat) : Option Verdict → Prop
  | none => c.first.games = 0 ∨ c.second.games = 0
  | some v =>
    (0 < c.first.games ∧ 0 < c.second.games) ∧
      (v.pValue * all - far ≤ tolerance * all ∧ far - v.pValue * all ≤ tolerance * all) ∧
      match v.leader with
      | .first => c.second.rate < c.first.rate ∧ far ≤ (significance + tolerance) * all
      | .second => c.first.rate < c.second.rate ∧ far ≤ (significance + tolerance) * all
      | .undecided => (significance - tolerance) * all ≤ far

def IsVerdict (c : Comparison) (out : Option Verdict) : Prop := Accepts c c.farSplits c.splits out

instance (c : Comparison) (far all : Nat) (out : Option Verdict) : Decidable (Accepts c far all out) := by
  match out with
  | none => exact inferInstanceAs (Decidable (_ ∨ _))
  | some ⟨_, .first⟩ => exact inferInstanceAs (Decidable (_ ∧ _ ∧ _ ∧ _))
  | some ⟨_, .second⟩ => exact inferInstanceAs (Decidable (_ ∧ _ ∧ _ ∧ _))
  | some ⟨_, .undecided⟩ => exact inferInstanceAs (Decidable (_ ∧ _ ∧ _ ≤ _))

def Comparison.countSplits (c : Comparison) (accepted : Nat → Bool) : Nat :=
  waysByKind (c.first.wins + c.second.wins) (c.first.draws + c.second.draws) (c.first.losses + c.second.losses)
    c.first.games accepted

theorem Comparison.countSplits_eq (c : Comparison) (accepted : Nat → Bool) :
    c.countSplits accepted = ways c.pool c.first.games accepted := waysByKind_eq _ _ _ _ _

theorem Comparison.pool_length (c : Comparison) : c.pool.length = c.first.games + c.second.games := by
  simp [Comparison.pool, Record.games]; omega

theorem Comparison.pool_sum (c : Comparison) : c.pool.sum = c.first.points + c.second.points := by
  simp [Comparison.pool, Record.points]; omega

/-- All ways, without looking at the points. -/
def Comparison.countAll (c : Comparison) : Nat := (row (c.first.games + c.second.games)).getD c.first.games 0

theorem Comparison.countAll_eq (c : Comparison) : c.countAll = c.splits := by
  unfold Comparison.countAll Comparison.splits
  rw [row_get, ways_all, pool_length]

instance (c : Comparison) (out : Option Verdict) : Decidable (IsVerdict c out) :=
  decidable_of_iff (Accepts c (c.countSplits c.asFar) c.countAll out) (by
    unfold IsVerdict; rw [c.countSplits_eq, c.countAll_eq]; exact Iff.rfl)

def verdict (c : Comparison) : Option Verdict :=
  if c.first.games = 0 ∨ c.second.games = 0 then none
  else
    let pValue := (c.countSplits c.asFar : Rat) / c.countAll
    some ⟨pValue,
      if significance < pValue then .undecided else if c.second.rate < c.first.rate then .first else .second⟩

theorem Comparison.splits_pos (c : Comparison) : 0 < c.splits := by
  unfold Comparison.splits
  rw [ways_all, pool_length]
  exact choose_pos _ _ (by omega)

theorem Record.rate_lt (a b : Record) (ha : 0 < a.games) (hb : 0 < b.games) :
    a.rate < b.rate ↔ a.points * b.games < b.points * a.games := by
  have pa : (0 : Rat) < a.games := Rat.natCast_pos.mpr ha
  have pb : (0 : Rat) < b.games := Rat.natCast_pos.mpr hb
  have ea : a.rate * (2 * a.games) = a.points := by
    unfold Record.rate; rw [Rat.div_def, Rat.mul_assoc, Rat.inv_mul_cancel _ (by grind), Rat.mul_one]
  have eb : b.rate * (2 * b.games) = b.points := by
    unfold Record.rate; rw [Rat.div_def, Rat.mul_assoc, Rat.inv_mul_cancel _ (by grind), Rat.mul_one]
  have p : (0 : Rat) < 2 * (a.games * b.games) := Rat.mul_pos (by decide) (Rat.mul_pos pa pb)
  have scaled : a.rate * (2 * (a.games * b.games)) < b.rate * (2 * (a.games * b.games)) ↔
      a.points * b.games < b.points * a.games := by
    rw [← Rat.natCast_lt_natCast, Rat.natCast_mul, Rat.natCast_mul, ← ea, ← eb]
    constructor <;> intro h <;> grind
  rw [← scaled]
  constructor
  · intro h; exact Rat.mul_lt_mul_of_pos_right h p
  · intro h
    by_cases l : a.rate < b.rate
    · exact l
    · have := Rat.mul_le_mul_of_nonneg_right (a := b.rate) (b := a.rate) (c := 2 * (a.games * b.games)) (by grind) (by grind)
      grind

/-- Equal rates have the p-value 1. -/
theorem farSplits_of_equal (c : Comparison) (h1 : 0 < c.first.games) (h2 : 0 < c.second.games)
    (h : c.first.rate = c.second.rate) : c.farSplits = c.splits := by
  have a := (not_congr (c.first.rate_lt c.second h1 h2)).mp (by grind)
  have b := (not_congr (c.second.rate_lt c.first h2 h1)).mp (by grind)
  have e : c.first.points * c.second.games = c.second.points * c.first.games := by omega
  have z : c.distance c.first.points = 0 := by
    unfold Comparison.distance
    have f : ((c.first.points + c.second.points : Nat) : Int) - (c.first.points : Int) = c.second.points := by omega
    rw [f, ← Int.natCast_mul, ← Int.natCast_mul, e]
    simp
  unfold Comparison.farSplits Comparison.splits
  exact ways_congr _ _ _ _ fun t _ => by simp [Comparison.asFar, z]

/-- With equal rates only p-values around 1 without a leader are accepted. -/
theorem IsVerdict.of_equal {c : Comparison} {v : Verdict} (h : IsVerdict c (some v))
    (equal : c.first.rate = c.second.rate) :
    1 - tolerance ≤ v.pValue ∧ v.pValue ≤ 1 + tolerance ∧ v.leader = .undecided := by
  obtain ⟨p, leader⟩ := v
  obtain ⟨⟨a, b⟩, ⟨u, l⟩, w⟩ := h
  have e := farSplits_of_equal c a b equal
  have n : (0 : Rat) < c.splits := Rat.natCast_pos.mpr c.splits_pos
  rw [e] at u l
  refine ⟨?_, ?_, ?_⟩
  · exact Rat.le_of_mul_le_mul_right (c := c.splits) (by grind) n
  · exact Rat.le_of_mul_le_mul_right (c := c.splits) (by grind) n
  · cases leader
    · have := w.1; grind
    · have := w.1; grind
    · rfl

def Comparison.swap (c : Comparison) : Comparison := ⟨c.second, c.first⟩

def Leader.swap : Leader → Leader
  | .first => .second
  | .second => .first
  | .undecided => .undecided

theorem Comparison.swap_pool (c : Comparison) : c.swap.pool = c.pool := by
  simp only [Comparison.pool, Comparison.swap]
  rw [Nat.add_comm c.second.wins, Nat.add_comm c.second.draws, Nat.add_comm c.second.losses]

theorem Comparison.swap_distance (c : Comparison) (t : Nat) (h : t ≤ c.first.points + c.second.points) :
    c.swap.distance (c.first.points + c.second.points - t) = c.distance t := by
  simp only [Comparison.distance, Comparison.swap]
  have a : ((c.first.points + c.second.points - t : Nat) : Int) = (c.first.points + c.second.points : Nat) - (t : Int) := by omega
  have b : ((c.second.points + c.first.points : Nat) : Int) - ((c.first.points + c.second.points : Nat) - (t : Int)) = t := by omega
  rw [a, b, ← Int.natAbs_neg]
  congr 1
  omega

theorem Comparison.swap_splits (c : Comparison) : c.swap.splits = c.splits ∧ c.swap.farSplits = c.farSplits := by
  have l := c.pool_length
  have s := c.pool_sum
  have g : c.swap.first.games = c.second.games := rfl
  have w : c.pool.length - c.second.games = c.first.games := by omega
  unfold Comparison.splits Comparison.farSplits
  rw [c.swap_pool, g]
  constructor <;> rw [ways_complement _ _ _ (by omega), w]
  refine ways_congr _ _ _ _ fun t h => ?_
  rw [s] at h ⊢
  have a := c.swap_distance t h
  have b := c.swap_distance c.first.points (by omega)
  have f : c.first.points + c.second.points - c.first.points = c.second.points := by omega
  rw [f] at b
  unfold Comparison.asFar
  rw [a, show c.swap.first.points = c.second.points from rfl, b]

/-- Swapping the two records keeps the accepted p-values and turns the leader around. -/
theorem isVerdict_swap (c : Comparison) (v : Verdict) :
    IsVerdict c.swap (some ⟨v.pValue, v.leader.swap⟩) ↔ IsVerdict c (some v) := by
  obtain ⟨p, leader⟩ := v
  unfold IsVerdict
  rw [c.swap_splits.1, c.swap_splits.2]
  cases leader <;> simp only [Accepts, Leader.swap, Comparison.swap] <;>
    constructor <;> intro ⟨⟨a, b⟩, d⟩ <;> exact ⟨⟨b, a⟩, d⟩

end MatchStatistics

open MatchStatistics in
theorem «R10-R3» : ∀ c : Comparison, IsVerdict c (verdict c) := by
  intro c
  unfold verdict
  split
  · assumption
  · rename_i h
    have h1 : 0 < c.first.games := by omega
    have h2 : 0 < c.second.games := by omega
    rw [c.countSplits_eq, c.countAll_eq]
    have p : (0 : Rat) < c.splits := Rat.natCast_pos.mpr c.splits_pos
    have e : (c.farSplits : Rat) / c.splits * c.splits = c.farSplits := by
      rw [Rat.div_def, Rat.mul_assoc, Rat.inv_mul_cancel _ (by grind), Rat.mul_one]
    have t := Rat.mul_nonneg tolerance_nonneg (Rat.le_of_lt p)
    refine ⟨⟨h1, h2⟩, ⟨?_, ?_⟩, ?_⟩
    · show (c.farSplits : Rat) / c.splits * c.splits - c.farSplits ≤ _
      rw [e]; grind
    · show (c.farSplits : Rat) - (c.farSplits : Rat) / c.splits * c.splits ≤ _
      rw [e]; grind
    · show match (if significance < (c.farSplits : Rat) / c.splits then Leader.undecided
          else if c.second.rate < c.first.rate then .first else .second) with
        | .first => c.second.rate < c.first.rate ∧ (c.farSplits : Rat) ≤ (significance + tolerance) * c.splits
        | .second => c.first.rate < c.second.rate ∧ (c.farSplits : Rat) ≤ (significance + tolerance) * c.splits
        | .undecided => (significance - tolerance) * c.splits ≤ (c.farSplits : Rat)
      split
      all_goals rename_i q; split at q
      all_goals try split at q
      all_goals try contradiction
      · rename_i u w
        have := Rat.mul_le_mul_of_nonneg_right (Rat.not_lt.mp u) (Rat.le_of_lt p)
        exact ⟨w, by grind⟩
      · rename_i u w
        have k := Rat.mul_le_mul_of_nonneg_right (Rat.not_lt.mp u) (Rat.le_of_lt p)
        refine ⟨?_, by grind⟩
        by_cases r : c.first.rate = c.second.rate
        · have f := farSplits_of_equal c h1 h2 r
          rw [e, f] at k
          rw [show significance = 1 / 20 from rfl] at k
          grind
        · grind
      · rename_i u
        have := Rat.mul_lt_mul_of_pos_right u p
        grind
