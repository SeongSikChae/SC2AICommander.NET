import ResourceLedger.Basic

namespace ResourceLedger

structure Purchase where
  funds : Resources
  price : Resources

def IsAffordable (p : Purchase) (answer : Bool) : Prop := answer = true ↔ Pays p.funds p.price

instance (p : Purchase) (answer : Bool) : Decidable (IsAffordable p answer) := by
  unfold IsAffordable; infer_instance

def affordable (p : Purchase) : Bool := decide (Pays p.funds p.price)

end ResourceLedger

open ResourceLedger in
theorem «R02-R4» : ∀ p : Purchase, IsAffordable p (affordable p) := by
  intro p
  simp [IsAffordable, affordable]
