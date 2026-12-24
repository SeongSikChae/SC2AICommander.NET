import ResourceLedger.Basic

namespace ResourceLedger

inductive Work where
  | unstarted
  | production
  | morph
  | construction

inductive Ending where
  | cancelled
  | destroyed

structure Abandoned where
  work : Work
  ending : Ending
  paid : Resources

/-- `back` is three quarters of `paid`, rounded up to a whole number. -/
def ThreeQuartersUp (paid back : Nat) : Prop := 3 * paid ≤ 4 * back ∧ 4 * back < 3 * paid + 4

instance (paid back : Nat) : Decidable (ThreeQuartersUp paid back) := by
  unfold ThreeQuartersUp; infer_instance

def Full (paid back : Resources) : Prop :=
  back.minerals = paid.minerals ∧ back.vespene = paid.vespene

def Partial (paid back : Resources) : Prop :=
  ThreeQuartersUp paid.minerals back.minerals ∧ ThreeQuartersUp paid.vespene back.vespene

def Nothing (back : Resources) : Prop := back.minerals = 0 ∧ back.vespene = 0

instance (paid back : Resources) : Decidable (Full paid back) := by unfold Full; infer_instance
instance (paid back : Resources) : Decidable (Partial paid back) := by unfold Partial; infer_instance
instance (back : Resources) : Decidable (Nothing back) := by unfold Nothing; infer_instance

def IsRefund (x : Abandoned) (back : Resources) : Prop :=
  match x.work, x.ending with
  | .unstarted, _ => Full x.paid back
  | .production, _ => Full x.paid back
  | .morph, _ => Partial x.paid back
  | .construction, .cancelled => Partial x.paid back
  | .construction, .destroyed => Nothing back

instance (x : Abandoned) (back : Resources) : Decidable (IsRefund x back) := by
  obtain ⟨work, ending, paid⟩ := x
  cases work <;> cases ending <;> unfold IsRefund <;> infer_instance

def threeQuarters (paid : Resources) : Resources :=
  ⟨paid.minerals - paid.minerals / 4, paid.vespene - paid.vespene / 4⟩

def refund (x : Abandoned) : Resources :=
  match x.work, x.ending with
  | .unstarted, _ => x.paid
  | .production, _ => x.paid
  | .morph, _ => threeQuarters x.paid
  | .construction, .cancelled => threeQuarters x.paid
  | .construction, .destroyed => ⟨0, 0⟩

end ResourceLedger

open ResourceLedger in
theorem «R02-R3» : ∀ x : Abandoned, IsRefund x (refund x) := by
  rintro ⟨work, ending, paid⟩
  cases work <;> cases ending <;>
    simp [IsRefund, refund, Full, Partial, Nothing, ThreeQuartersUp, threeQuarters] <;> omega
