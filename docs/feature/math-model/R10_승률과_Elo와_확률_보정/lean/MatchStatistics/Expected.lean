import MatchStatistics.Basic

namespace MatchStatistics

/-- What a player's expected score depends on. -/
structure Pairing where
  rating : Rat
  opponent : Rat

/-- How far the opponent is ahead. -/
def Pairing.gap (p : Pairing) : Rat := p.opponent - p.rating

/- The expected score is `1 / (1 + 10 ^ (gap / 400))`. For `0 < x < 1` it is at least `x` when
`10 ^ (gap / 400) ≤ (1 - x) / x`. Raising both sides to `400 * gap.den` leaves whole exponents. -/

def scoreSide (gap x : Rat) : Rat := 10 ^ gap.num.toNat * x ^ (400 * gap.den)

def restSide (gap x : Rat) : Rat := 10 ^ (-gap.num).toNat * (1 - x) ^ (400 * gap.den)

/-- `x` is not above the expected score. -/
def UpToExpected (gap x : Rat) : Prop := x ≤ 0 ∨ (x < 1 ∧ scoreSide gap x ≤ restSide gap x)

/-- `x` is not below the expected score. -/
def FromExpected (gap x : Rat) : Prop := 1 ≤ x ∨ (0 < x ∧ restSide gap x ≤ scoreSide gap x)

instance (gap x : Rat) : Decidable (UpToExpected gap x) := by unfold UpToExpected; infer_instance
instance (gap x : Rat) : Decidable (FromExpected gap x) := by unfold FromExpected; infer_instance

/-- The expected score is within `margin` of `x`. -/
def NearExpected (gap margin x : Rat) : Prop := UpToExpected gap (x - margin) ∧ FromExpected gap (x + margin)

instance (gap margin x : Rat) : Decidable (NearExpected gap margin x) := by unfold NearExpected; infer_instance

def IsExpected (p : Pairing) (out : Rat) : Prop := NearExpected p.gap tolerance out

instance (p : Pairing) (out : Rat) : Decidable (IsExpected p out) := by unfold IsExpected; infer_instance

/-- The expected score, rounded down to the grid. -/
def expectedAt (gap : Rat) : Rat := gridSearch fun x => decide (UpToExpected gap x)

def expected (p : Pairing) : Rat := expectedAt p.gap

theorem scoreSide_mono (gap : Rat) {x y : Rat} (h0 : 0 ≤ x) (h : x ≤ y) : scoreSide gap x ≤ scoreSide gap y :=
  Rat.mul_le_mul_of_nonneg_left (pow_mono h0 h _) (Rat.pow_nonneg (by decide))

theorem restSide_anti (gap : Rat) {x y : Rat} (h1 : y ≤ 1) (h : x ≤ y) : restSide gap y ≤ restSide gap x :=
  Rat.mul_le_mul_of_nonneg_left (pow_mono (by grind) (by grind) _) (Rat.pow_nonneg (by decide))

theorem pow_strict {x y : Rat} (h0 : 0 ≤ x) (h : x < y) (n : Nat) : x ^ (n + 1) < y ^ (n + 1) := by
  rw [Rat.pow_succ, Rat.pow_succ]
  have a := Rat.mul_le_mul_of_nonneg_right (pow_mono h0 (by grind : x ≤ y) n) h0
  have b : 0 < y ^ n * (y - x) := Rat.mul_pos (Rat.pow_pos (by grind)) (by grind)
  grind

theorem scoreSide_strict (gap : Rat) {x y : Rat} (h0 : 0 ≤ x) (h : x < y) : scoreSide gap x < scoreSide gap y := by
  unfold scoreSide
  have p : 400 * gap.den = (400 * gap.den - 1) + 1 := by have := gap.den_pos; omega
  rw [p]
  exact Rat.mul_lt_mul_of_pos_left (pow_strict h0 h _) (Rat.pow_pos (by decide))

theorem UpToExpected.mono {gap x y : Rat} (h : UpToExpected gap y) (hxy : x ≤ y) : UpToExpected gap x := by
  unfold UpToExpected at *
  by_cases h0 : x ≤ 0
  · exact .inl h0
  · right
    rcases h with h | ⟨h1, h2⟩
    · grind
    · have a := scoreSide_mono gap (x := x) (y := y) (by grind) hxy
      have b := restSide_anti gap (x := x) (y := y) (by grind) hxy
      exact ⟨by grind, by grind⟩

theorem FromExpected.of_not {gap x y : Rat} (h : ¬ UpToExpected gap x) (hxy : x ≤ y) : FromExpected gap y := by
  unfold UpToExpected at h
  unfold FromExpected
  by_cases h1 : 1 ≤ y
  · exact .inl h1
  · right
    have a := scoreSide_mono gap (x := x) (y := y) (by grind) hxy
    have b := restSide_anti gap (x := x) (y := y) (by grind) hxy
    exact ⟨by grind, by grind⟩

/-- Nothing is on both sides of the expected score, except the score. -/
theorem UpToExpected.le {gap x y : Rat} (hx : UpToExpected gap x) (hy : FromExpected gap y) : x ≤ y := by
  by_cases l : x ≤ y
  · exact l
  · exfalso
    unfold UpToExpected at hx
    unfold FromExpected at hy
    rcases hy with h | ⟨y0, hy⟩ <;> rcases hx with g | ⟨x1, hx⟩
    · grind
    · grind
    · grind
    · have a := scoreSide_strict gap (x := y) (y := x) (by grind) (by grind)
      have b := restSide_anti gap (x := y) (y := x) (by grind) (by grind)
      grind

theorem not_upToExpected_one (gap : Rat) : ¬ UpToExpected gap 1 := by unfold UpToExpected; grind

theorem expectedAt_near (gap margin : Rat) (wide : 1 / 1099511627776 ≤ margin) :
    NearExpected gap margin (expectedAt gap) ∧ 0 ≤ expectedAt gap ∧ expectedAt gap < 1 := by
  have h := gridSearch_spec (fun x => decide (UpToExpected gap x)) (decide_eq_true (.inl Rat.le_refl))
    (decide_eq_false (not_upToExpected_one gap))
  have small : (0 : Rat) ≤ 1 / 1099511627776 := by decide +kernel
  exact ⟨⟨(of_decide_eq_true h.1).mono (by unfold expectedAt; grind),
    .of_not (of_decide_eq_false h.2.1) (by unfold expectedAt; grind)⟩, h.2.2⟩

/-- Two accepted scores differ by two margins at most. -/
theorem NearExpected.close {gap margin x y : Rat} (hx : NearExpected gap margin x) (hy : NearExpected gap margin y) :
    x - y ≤ 2 * margin := by
  have := hx.1.le hy.2
  grind

theorem fromExpected_mirror (gap x : Rat) : FromExpected (-gap) (1 - x) ↔ UpToExpected gap x := by
  have a : scoreSide (-gap) (1 - x) = restSide gap x := by simp [scoreSide, restSide]
  have b : restSide (-gap) (1 - x) = scoreSide gap x := by
    have : 1 - (1 - x) = x := by grind
    simp [scoreSide, restSide, this]
  unfold FromExpected UpToExpected
  rw [a, b]
  constructor <;> intro h <;> grind

/-- The expected scores of the two players add up to one. -/
theorem nearExpected_mirror (gap margin x : Rat) :
    NearExpected (-gap) margin (1 - x) ↔ NearExpected gap margin x := by
  have a := fromExpected_mirror gap (x - margin)
  have b := fromExpected_mirror (-gap) (1 - x - margin)
  have c : 1 - (x - margin) = 1 - x + margin := by grind
  have d : 1 - (1 - x - margin) = x + margin := by grind
  have e : -(-gap) = gap := by grind
  rw [c] at a
  rw [d, e] at b
  unfold NearExpected
  rw [a, ← b]
  exact And.comm

theorem isExpected_mirror (p : Pairing) (x : Rat) : IsExpected ⟨p.opponent, p.rating⟩ (1 - x) ↔ IsExpected p x := by
  have : (Pairing.mk p.opponent p.rating).gap = -p.gap := by simp only [Pairing.gap]; grind
  unfold IsExpected
  rw [this]
  exact nearExpected_mirror _ _ _

/-- With the opponent `400 * k` ahead the expected score is the fraction `1 / (1 + 10 ^ k)`. -/
theorem expected_at_multiple (k : Nat) (x : Rat) (h : x * (1 + 10 ^ k) = 1) :
    UpToExpected ((400 * k : Nat) : Rat) x ∧ FromExpected ((400 * k : Nat) : Rat) x := by
  have t : (0 : Rat) < 10 ^ k := Rat.pow_pos (by decide)
  have x0 : 0 < x := by
    by_cases c : 0 < x
    · exact c
    · have := Rat.mul_nonneg (a := -x) (b := 1 + 10 ^ k) (by grind) (by grind)
      grind
  have x1 : x < 1 := by have := Rat.mul_pos x0 t; grind
  have e : scoreSide ((400 * k : Nat) : Rat) x = restSide ((400 * k : Nat) : Rat) x := by
    have r : 1 - x = 10 ^ k * x := by grind
    have split (a b : Rat) (n : Nat) : (a * b) ^ n = a ^ n * b ^ n := by
      induction n with
      | zero => simp
      | succ n ih => rw [Rat.pow_succ, Rat.pow_succ, Rat.pow_succ, ih]; grind
    have join (a : Rat) (m n : Nat) : (a ^ m) ^ n = a ^ (n * m) := by
      induction n with
      | zero => simp
      | succ n ih =>
        rw [Rat.pow_succ, ih, Nat.succ_mul]
        generalize n * m = l
        clear ih
        induction m with
        | zero => simp
        | succ m im => rw [Rat.pow_succ, ← Nat.add_assoc, Rat.pow_succ, ← im]; grind
    unfold scoreSide restSide
    have n : ((400 * k : Nat) : Rat).num = (400 * k : Nat) := Rat.num_natCast _
    have d : ((400 * k : Nat) : Rat).den = 1 := Rat.den_natCast _
    have z : (-((400 * k : Nat) : Int)).toNat = 0 := by omega
    rw [r, split, join, n, d, z, Int.toNat_natCast, Rat.pow_zero, Rat.one_mul]
  exact ⟨.inr ⟨x1, by rw [e]; exact Rat.le_refl⟩, .inr ⟨x0, by rw [e]; exact Rat.le_refl⟩⟩

end MatchStatistics

theorem «R10-R4» : ∀ p : MatchStatistics.Pairing, MatchStatistics.IsExpected p (MatchStatistics.expected p) :=
  fun p => (MatchStatistics.expectedAt_near p.gap MatchStatistics.tolerance (by decide +kernel)).1
