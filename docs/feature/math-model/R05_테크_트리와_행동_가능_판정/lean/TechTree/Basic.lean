namespace TechTree

/-- A kind of unit or structure, or a research, by its number in the SC2 API. The two number
separately: the same number can name one of each. -/
inductive Target where
  | unit (id : Nat)
  | upgrade (id : Nat)

instance : DecidableEq Target
  | .unit a, .unit b => decidable_of_iff (a = b) (by simp)
  | .upgrade a, .upgrade b => decidable_of_iff (a = b) (by simp)
  | .unit _, .upgrade _ => isFalse (by simp)
  | .upgrade _, .unit _ => isFalse (by simp)

/-- One way to order a target: from which kind, how many come out, whether the source is used up,
and what else it takes. -/
structure Method where
  source : Nat
  count : Nat := 1
  consumes : Bool := false
  building : Option Nat := none
  upgrade : Option Nat := none
  techLab : Bool := false
  noAddOn : Bool := false
  emptyQueue : Bool := false
  unique : Bool := false
deriving DecidableEq

end TechTree
