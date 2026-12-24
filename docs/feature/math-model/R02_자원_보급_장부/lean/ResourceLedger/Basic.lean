namespace ResourceLedger

structure Resources where
  minerals : Nat
  vespene : Nat

/-- Counted in halves, so 1 is half a supply. `provided` is the plain sum, which may pass the limit. -/
structure Supply where
  used : Nat
  provided : Nat

structure Account where
  funds : Resources
  supply : Supply

/-- 200 supply, in halves. -/
def supplyLimit : Nat := 400

def Supply.usable (s : Supply) : Nat := min s.provided supplyLimit

def Pays (funds price : Resources) : Prop :=
  price.minerals ≤ funds.minerals ∧ price.vespene ≤ funds.vespene

instance (funds price : Resources) : Decidable (Pays funds price) := by unfold Pays; infer_instance

/-- Something that needs no supply fits even while more is used than provided. -/
def Fits (s : Supply) (need : Nat) : Prop := need = 0 ∨ s.used + need ≤ s.usable

instance (s : Supply) (need : Nat) : Decidable (Fits s need) := by unfold Fits; infer_instance

inductive Event where
  | income (amount : Resources)
  | spend (amount : Resources)
  | refund (amount : Resources)
  | occupy (used : Nat)
  | restore (used : Nat)
  | complete (provided : Nat)
  | lose (used provided : Nat)

def Possible (a : Account) : Event → Prop
  | .income _ => True
  | .spend amount => Pays a.funds amount
  | .refund _ => True
  | .occupy used => Fits a.supply used
  | .restore _ => True
  | .complete _ => True
  | .lose used provided => used ≤ a.supply.used ∧ provided ≤ a.supply.provided

instance (a : Account) (e : Event) : Decidable (Possible a e) := by
  cases e <;> unfold Possible <;> infer_instance

def zero : Account := ⟨⟨0, 0⟩, ⟨0, 0⟩⟩

def gain : Event → Account
  | .income amount => ⟨amount, ⟨0, 0⟩⟩
  | .spend _ => zero
  | .refund amount => ⟨amount, ⟨0, 0⟩⟩
  | .occupy used => ⟨⟨0, 0⟩, ⟨used, 0⟩⟩
  | .restore used => ⟨⟨0, 0⟩, ⟨used, 0⟩⟩
  | .complete provided => ⟨⟨0, 0⟩, ⟨0, provided⟩⟩
  | .lose _ _ => zero

def loss : Event → Account
  | .income _ => zero
  | .spend amount => ⟨amount, ⟨0, 0⟩⟩
  | .refund _ => zero
  | .occupy _ => zero
  | .restore _ => zero
  | .complete _ => zero
  | .lose used provided => ⟨⟨0, 0⟩, ⟨used, provided⟩⟩

def apply (a : Account) (e : Event) : Account :=
  ⟨⟨a.funds.minerals + (gain e).funds.minerals - (loss e).funds.minerals,
    a.funds.vespene + (gain e).funds.vespene - (loss e).funds.vespene⟩,
   ⟨a.supply.used + (gain e).supply.used - (loss e).supply.used,
    a.supply.provided + (gain e).supply.provided - (loss e).supply.provided⟩⟩

end ResourceLedger
