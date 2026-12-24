import ResourceLedger.Basic

namespace ResourceLedger

/-- `target` and `source` are values from the game data table, which include earlier stages. -/
structure Order where
  count : Nat
  target : Resources
  source : Resources
  source_le : source.minerals ≤ count * target.minerals ∧ source.vespene ≤ count * target.vespene

def IsOrderCost (o : Order) (cost : Resources) : Prop :=
  o.source.minerals + cost.minerals = o.count * o.target.minerals ∧
  o.source.vespene + cost.vespene = o.count * o.target.vespene

instance (o : Order) (cost : Resources) : Decidable (IsOrderCost o cost) := by
  unfold IsOrderCost; infer_instance

def orderCost (o : Order) : Resources :=
  ⟨o.count * o.target.minerals - o.source.minerals, o.count * o.target.vespene - o.source.vespene⟩

end ResourceLedger

open ResourceLedger in
theorem «R02-R2» : ∀ o : Order, IsOrderCost o (orderCost o) := by
  intro o
  have := o.source_le
  simp only [IsOrderCost, orderCost]
  omega
