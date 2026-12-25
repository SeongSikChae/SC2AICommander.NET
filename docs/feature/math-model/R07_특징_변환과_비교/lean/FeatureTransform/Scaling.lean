namespace FeatureTransform

/-- The values that are divided by a constant. The last three are map layers. -/
inductive Field where
  | gameLoop | minerals | vespene | supplyUsed | supplyCap | workerCount | mineralRate | vespeneRate
  | x | y | loopsSinceSeen | inProgress | ownUnits | enemyUnits | visibility

def Field.constant : Field → Nat
  | .gameLoop => 40320
  | .minerals => 2000
  | .vespene => 2000
  | .supplyUsed => 200
  | .supplyCap => 200
  | .workerCount => 200
  | .mineralRate => 3000
  | .vespeneRate => 1000
  | .x => 160
  | .y => 160
  | .loopsSinceSeen => 40320
  | .inProgress => 8
  | .ownUnits => 16
  | .enemyUnits => 16
  | .visibility => 2

def Field.isPosition : Field → Bool
  | .x => true
  | .y => true
  | .gameLoop => false
  | .minerals => false
  | .vespene => false
  | .supplyUsed => false
  | .supplyCap => false
  | .workerCount => false
  | .mineralRate => false
  | .vespeneRate => false
  | .loopsSinceSeen => false
  | .inProgress => false
  | .ownUnits => false
  | .enemyUnits => false
  | .visibility => false

/-- A field with its value before scaling: a distance in map cells for a position, else a whole
number. -/
structure Quantity where
  field : Field
  raw : Rat
  nonneg : 0 ≤ raw
  bounded : if field.isPosition then raw ≤ 160 else raw.den = 1 ∧ raw < 2097152

def Quantity.exact (q : Quantity) : Rat := q.raw / q.field.constant

/-- 2^-22, relative to the exact value. -/
def rounding : Rat := 1 / 4194304

def IsScaled (q : Quantity) (out : Rat) : Prop :=
  q.exact - q.exact * rounding ≤ out ∧ out ≤ q.exact + q.exact * rounding

instance (q : Quantity) (out : Rat) : Decidable (IsScaled q out) := by
  unfold IsScaled; infer_instance

def scaled (q : Quantity) : Rat := q.exact

/-- A quantity with any scaled value that is right for it. -/
structure ScaledQuantity extends Quantity where
  value : Rat
  right : IsScaled toQuantity value

def IsRestored (s : ScaledQuantity) (out : Rat) : Prop :=
  if s.field.isPosition then s.raw - 1 / 4096 ≤ out ∧ out ≤ s.raw + 1 / 4096 else out = s.raw

instance (s : ScaledQuantity) (out : Rat) : Decidable (IsRestored s out) := by
  unfold IsRestored; infer_instance

/-- What a scaled value gives back without knowing what it was made from. -/
def unscale (field : Field) (value : Rat) : Rat :=
  if field.isPosition then value * field.constant
  else ((value * field.constant + 1 / 2).floor : Rat)

def restored (s : ScaledQuantity) : Rat := unscale s.field s.value

theorem Field.constant_pos (field : Field) : (0 : Rat) < field.constant := by
  cases field <;> decide

theorem exact_mul (q : Quantity) : q.exact * q.field.constant = q.raw :=
  Rat.div_mul_cancel (Rat.ne_of_gt q.field.constant_pos)

theorem exact_nonneg (q : Quantity) : 0 ≤ q.exact := by
  unfold Quantity.exact
  rw [Rat.div_def]
  exact Rat.mul_nonneg q.nonneg (Rat.le_of_lt (Rat.inv_pos.mpr q.field.constant_pos))

end FeatureTransform

open FeatureTransform in
theorem «R07-R2» : ∀ q : Quantity, IsScaled q (scaled q) := by
  intro q
  have := exact_nonneg q
  unfold IsScaled scaled rounding
  constructor <;> grind

open FeatureTransform in
theorem «R07-R3» : ∀ s : ScaledQuantity, IsRestored s (restored s) := by
  intro s
  have positive := Rat.le_of_lt s.field.constant_pos
  have back := exact_mul s.toQuantity
  have low := Rat.mul_le_mul_of_nonneg_right s.right.1 positive
  have high := Rat.mul_le_mul_of_nonneg_right s.right.2 positive
  have bounded := s.bounded
  have nonneg := s.nonneg
  unfold rounding at low high
  unfold IsRestored restored unscale
  cases kind : s.field.isPosition
  · simp only [kind, Bool.false_eq_true, ite_false] at bounded ⊢
    have whole : s.raw = (s.raw.num : Rat) := by apply Rat.ext <;> simp [bounded.1]
    have small := bounded.2
    have nearest : (s.value * s.field.constant + 1 / 2).floor = s.raw.num := by
      apply Int.le_antisymm
      · apply Int.le_of_lt_add_one
        rw [Rat.floor_lt_iff, Rat.intCast_add, ← whole]
        grind
      · rw [Rat.le_floor_iff, ← whole]
        grind
    rw [nearest, ← whole]
  · simp only [kind, ite_true] at bounded ⊢
    constructor <;> grind
