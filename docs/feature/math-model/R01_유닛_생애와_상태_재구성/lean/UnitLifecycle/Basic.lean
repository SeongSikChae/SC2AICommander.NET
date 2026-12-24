namespace UnitLifecycle

/-- What one event does to the unit it names. -/
inductive Change where
  | born (type owner : Nat)
  | init (type owner : Nat)
  | done
  | died
  | typeChange (type : Nat)
  | ownerChange (owner : Nat)

/-- An injective encoding, so that equality is decided without the generated `ctorIdx`, whose compiled
code is not its definition. -/
def Change.code : Change → Nat × Nat × Nat
  | .born t o => (0, t, o)
  | .init t o => (1, t, o)
  | .done => (2, 0, 0)
  | .died => (3, 0, 0)
  | .typeChange t => (4, t, 0)
  | .ownerChange o => (5, o, 0)

theorem Change.code_injective (a b : Change) : a.code = b.code ↔ a = b := by
  cases a <;> cases b <;> simp [Change.code]

instance : DecidableEq Change := fun a b => decidable_of_iff _ (Change.code_injective a b)

structure Event where
  loop : Nat
  tag : Nat
  change : Change
  deriving DecidableEq

/-- A live unit. `complete` is false from the start of construction until it is finished. -/
structure LiveUnit where
  tag : Nat
  type : Nat
  owner : Nat
  complete : Bool
  deriving DecidableEq

abbrev Ascending (tags : List Nat) : Prop := tags.Pairwise (· < ·)

/-- The live units of one moment, each tag once, in increasing tag order. -/
structure State where
  units : List LiveUnit
  ascending : Ascending (units.map (·.tag))

/-- Events in the order of the replay file, and the game loop asked about. -/
structure Query where
  events : List Event
  chronological : (events.map (·.loop)).Pairwise (· ≤ ·)
  loop : Nat

/-- Whether a change fits the unit that is live under its tag (`none`: no live unit). -/
def fits : Option LiveUnit → Change → Bool
  | none, .born _ _ => true
  | none, .init _ _ => true
  | none, .done => false
  | none, .died => false
  | none, .typeChange _ => false
  | none, .ownerChange _ => false
  | some _, .born _ _ => false
  | some _, .init _ _ => false
  | some u, .done => !u.complete
  | some _, .died => true
  | some _, .typeChange _ => true
  | some _, .ownerChange _ => true

/-- The unit under `tag` after a change that fits. -/
def apply (tag : Nat) : Option LiveUnit → Change → Option LiveUnit
  | _, .born t o => some ⟨tag, t, o, true⟩
  | _, .init t o => some ⟨tag, t, o, false⟩
  | u, .done => u.map fun u => { u with complete := true }
  | _, .died => none
  | u, .typeChange t => u.map fun u => { u with type := t }
  | u, .ownerChange o => u.map fun u => { u with owner := o }

/-- One step of a unit's life: a change that does not fit leaves it as it was. -/
def step (tag : Nat) (u : Option LiveUnit) (c : Change) : Option LiveUnit :=
  if fits u c then apply tag u c else u

/-- The unit under `tag` after `events`, looking only at the events of that tag. -/
def life (events : List Event) (tag : Nat) : Option LiveUnit :=
  ((events.filter (·.tag == tag)).map (·.change)).foldl (step tag) none

end UnitLifecycle
