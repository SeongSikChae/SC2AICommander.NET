import ResourceLedger.Basic

namespace ResourceLedger

structure SupplyQuestion where
  supply : Supply
  need : Nat

inductive SupplyVerdict where
  | fits
  | blocked
  | overLimit

def IsSupplyVerdict (q : SupplyQuestion) : SupplyVerdict → Prop
  | .fits => Fits q.supply q.need
  | .blocked => ¬ Fits q.supply q.need ∧ q.supply.used + q.need ≤ supplyLimit
  | .overLimit => ¬ Fits q.supply q.need ∧ supplyLimit < q.supply.used + q.need

instance (q : SupplyQuestion) (v : SupplyVerdict) : Decidable (IsSupplyVerdict q v) := by
  cases v <;> unfold IsSupplyVerdict <;> infer_instance

def supplyVerdict (q : SupplyQuestion) : SupplyVerdict :=
  if Fits q.supply q.need then .fits
  else if q.supply.used + q.need ≤ supplyLimit then .blocked
  else .overLimit

end ResourceLedger

open ResourceLedger in
theorem «R02-R5» : ∀ q : SupplyQuestion, IsSupplyVerdict q (supplyVerdict q) := by
  intro q
  unfold supplyVerdict
  split
  · assumption
  · split
    · exact ⟨by assumption, by assumption⟩
    · exact ⟨by assumption, by omega⟩
