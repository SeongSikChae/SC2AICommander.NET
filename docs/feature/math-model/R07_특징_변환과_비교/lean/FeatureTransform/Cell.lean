namespace FeatureTransform

/-- A playable area in whole map cells and a position in the same coordinates. -/
structure Location where
  left : Nat
  bottom : Nat
  right : Nat
  top : Nat
  x : Rat
  y : Rat
  fits : left < right ∧ right ≤ left + 160 ∧ bottom < top ∧ top ≤ bottom + 160 ∧ 0 ≤ x ∧ 0 ≤ y

structure Cell where
  row : Nat
  column : Nat

def Location.IsInside (l : Location) : Prop :=
  (l.left : Rat) ≤ l.x ∧ l.x < (l.right : Rat) ∧ (l.bottom : Rat) ≤ l.y ∧ l.y < (l.top : Rat)

instance (l : Location) : Decidable l.IsInside := by unfold Location.IsInside; infer_instance

/-- A cell covers two map cells each way, with its left and lower edge and without the other two. -/
def IsCellOf (l : Location) : Option Cell → Prop
  | none => ¬l.IsInside
  | some cell => l.IsInside ∧
      (l.left : Rat) + 2 * (cell.column : Rat) ≤ l.x ∧
      l.x < (l.left : Rat) + 2 * (cell.column : Rat) + 2 ∧
      (l.bottom : Rat) + 2 * (cell.row : Rat) ≤ l.y ∧
      l.y < (l.bottom : Rat) + 2 * (cell.row : Rat) + 2

instance (l : Location) (out : Option Cell) : Decidable (IsCellOf l out) := by
  cases out <;> unfold IsCellOf <;> infer_instance

def halfDistance (start position : Rat) : Nat := ((position - start) / 2).floor.toNat

def cellOf (l : Location) : Option Cell :=
  if l.IsInside then some ⟨halfDistance l.bottom l.y, halfDistance l.left l.x⟩ else none

theorem halfDistance_spec (start position : Rat) (h : start ≤ position) :
    start + 2 * (halfDistance start position : Rat) ≤ position ∧
      position < start + 2 * (halfDistance start position : Rat) + 2 := by
  have nonneg : 0 ≤ ((position - start) / 2).floor := Rat.le_floor_iff.mpr (by grind)
  have cast : (halfDistance start position : Rat) = (((position - start) / 2).floor : Rat) := by
    unfold halfDistance
    rw [← Rat.intCast_natCast, Int.toNat_of_nonneg nonneg]
  have low := Rat.floor_le ((position - start) / 2)
  have high := Rat.lt_floor_add_one ((position - start) / 2)
  rw [Rat.intCast_add] at high
  rw [cast]
  constructor <;> grind

end FeatureTransform

open FeatureTransform in
theorem «R07-R1» : ∀ l : Location, IsCellOf l (cellOf l) := by
  intro l
  unfold cellOf
  split
  · rename_i inside
    have across := halfDistance_spec l.left l.x inside.1
    have up := halfDistance_spec l.bottom l.y inside.2.2.1
    exact ⟨inside, across.1, across.2, up.1, up.2⟩
  · assumption
