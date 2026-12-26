namespace UnitMemory

/-- Whose unit it is, seen from the observing player. -/
inductive Side where
  | own
  | enemy
  | neutral

/-- An injective encoding, so that equality is decided without the generated `ctorIdx`, whose compiled
code is not its definition. -/
def Side.code : Side → Nat
  | .own => 0
  | .enemy => 1
  | .neutral => 2

theorem Side.code_injective (a b : Side) : a.code = b.code ↔ a = b := by
  cases a <;> cases b <;> simp [Side.code]

instance : DecidableEq Side := fun a b => decidable_of_iff _ (Side.code_injective a b)

/-- What is known about the place where a unit was last shown. -/
inductive Place where
  /-- The place has not been in view since, and no snapshot there was the unit's. -/
  | unchecked
  /-- A snapshot of the unit stands there. -/
  | snapshot
  /-- The place was in view and the observation did not show the unit, or the snapshot there is gone or is another
  unit's. -/
  | empty

def Place.code : Place → Nat
  | .unchecked => 0
  | .snapshot => 1
  | .empty => 2

theorem Place.code_injective (a b : Place) : a.code = b.code ↔ a = b := by
  cases a <;> cases b <;> simp [Place.code]

instance : DecidableEq Place := fun a b => decidable_of_iff _ (Place.code_injective a b)

/-- A live unit, with the fields of the state that two moments are compared by. -/
structure LiveUnit where
  tag : Nat
  type : Nat
  owner : Nat
  complete : Bool
  deriving DecidableEq

/-- An enemy or neutral unit as it was last shown. -/
structure Remembered where
  tag : Nat
  side : Side
  type : Nat
  owner : Nat
  complete : Bool
  x : Rat
  y : Rat
  seen : Nat
  place : Place
  deriving DecidableEq

/-- A unit that an observation shows under its own tag. -/
structure Sighting where
  tag : Nat
  side : Side
  type : Nat
  owner : Nat
  complete : Bool
  x : Rat
  y : Rat
  deriving DecidableEq

/-- What an observation still shows of a unit out of view. `tag` is not the tag of that unit. -/
structure Snapshot where
  tag : Nat
  side : Side
  type : Nat
  complete : Bool
  x : Rat
  y : Rat
  deriving DecidableEq

abbrev Ascending (tags : List Nat) : Prop := tags.Pairwise (· < ·)

/-- `linked` holds the tags of the standing snapshots whose unit is known. -/
structure Memory where
  /-- Units of the observing player. -/
  own : List LiveUnit
  /-- Enemy and neutral units. -/
  others : List Remembered
  linked : List Nat

def Memory.Valid (m : Memory) : Prop :=
  Ascending (m.own.map (·.tag)) ∧ Ascending (m.others.map (·.tag)) ∧
  (∀ u ∈ m.own, ∀ r ∈ m.others, u.tag ≠ r.tag) ∧ (∀ r ∈ m.others, r.side ≠ .own) ∧ Ascending m.linked

instance (m : Memory) : Decidable m.Valid := by unfold Memory.Valid; infer_instance

/-- The parts of one observation that the memory follows. -/
structure Sightings where
  dead : List Nat
  shown : List Sighting
  snapshots : List Snapshot
  deriving DecidableEq

def Sightings.Valid (s : Sightings) : Prop :=
  Ascending s.dead ∧ Ascending (s.shown.map (·.tag)) ∧ Ascending (s.snapshots.map (·.tag)) ∧
  (∀ q ∈ s.snapshots, q.side ≠ .own) ∧
  s.snapshots.Pairwise fun p q => ¬(p.side = q.side ∧ p.x = q.x ∧ p.y = q.y)

instance (s : Sightings) : Decidable s.Valid := by unfold Sightings.Valid; infer_instance

/-- One observation and the memory before it. `visible` holds the map cells in view. -/
structure Step where
  loop : Nat
  visible : List (Nat × Nat)
  memory : Memory
  sightings : Sightings
  valid : memory.Valid ∧ sightings.Valid ∧ ∀ r ∈ memory.others, r.seen ≤ loop

def Step.Dead (s : Step) (tag : Nat) : Prop := tag ∈ s.sightings.dead

def Step.Shown (s : Step) (tag : Nat) : Prop := ∃ v ∈ s.sightings.shown, v.tag = tag

/-- Neither shown nor reported dead. -/
def Step.Unseen (s : Step) (tag : Nat) : Prop := ¬ s.Dead tag ∧ ¬ s.Shown tag

instance (s : Step) (tag : Nat) : Decidable (s.Dead tag) := by unfold Step.Dead; infer_instance

instance (s : Step) (tag : Nat) : Decidable (s.Shown tag) := by unfold Step.Shown; infer_instance

instance (s : Step) (tag : Nat) : Decidable (s.Unseen tag) := by unfold Step.Unseen; infer_instance

section Collect

variable {α : Type} (key : α → Nat)

def put (a : α) : List α → List α
  | [] => [a]
  | b :: rest =>
    if key a < key b then a :: b :: rest
    else if key a = key b then a :: rest
    else b :: put a rest

/-- The items in increasing key order. -/
def collect (items : List α) : List α := items.foldr (put key) []

theorem mem_of_mem_put (a x : α) (items : List α) (h : x ∈ put key a items) : x = a ∨ x ∈ items := by
  induction items with
  | nil => simpa [put] using h
  | cons b rest ih =>
    unfold put at h
    split at h
    · simpa using h
    · split at h
      · rcases List.mem_cons.mp h with h | h <;> simp [h]
      · rcases List.mem_cons.mp h with h | h
        · simp [h]
        · rcases ih h with h | h <;> simp [h]

theorem mem_put_self (a : α) (items : List α) : a ∈ put key a items := by
  induction items with
  | nil => simp [put]
  | cons b rest ih =>
    unfold put
    split
    · simp
    · split <;> simp [ih]

theorem mem_put_of_mem (a x : α) (items : List α) (hx : x ∈ items) (h : key a ≠ key x) :
    x ∈ put key a items := by
  induction items with
  | nil => simp at hx
  | cons b rest ih =>
    unfold put
    split
    · exact List.mem_cons_of_mem _ hx
    · split
      · rename_i heq
        rcases List.mem_cons.mp hx with rfl | hx
        · exact absurd heq h
        · exact List.mem_cons_of_mem _ hx
      · rcases List.mem_cons.mp hx with rfl | hx
        · simp
        · exact List.mem_cons_of_mem _ (ih hx)

theorem ascending_put (a : α) (items : List α) (h : Ascending (items.map key)) :
    Ascending ((put key a items).map key) := by
  rw [Ascending, List.pairwise_map] at h ⊢
  induction items with
  | nil => simp [put]
  | cons b rest ih =>
    rw [List.pairwise_cons] at h
    unfold put
    split
    · rename_i lt
      refine List.pairwise_cons.mpr ⟨?_, List.pairwise_cons.mpr h⟩
      intro x hx
      rcases List.mem_cons.mp hx with rfl | hx
      · exact lt
      · exact Nat.lt_trans lt (h.1 x hx)
    · split
      · rename_i eq
        exact List.pairwise_cons.mpr ⟨fun x hx => eq ▸ h.1 x hx, h.2⟩
      · refine List.pairwise_cons.mpr ⟨?_, ih h.2⟩
        intro x hx
        rcases mem_of_mem_put key a x rest hx with rfl | hx
        · omega
        · exact h.1 x hx

theorem ascending_collect (items : List α) : Ascending ((collect key items).map key) := by
  induction items with
  | nil => simp [collect]
  | cons a rest ih => exact ascending_put key a _ ih

theorem mem_of_mem_collect (items : List α) (x : α) (h : x ∈ collect key items) : x ∈ items := by
  induction items with
  | nil => simp [collect] at h
  | cons a rest ih =>
    rcases mem_of_mem_put key a x _ h with rfl | h
    · simp
    · exact List.mem_cons_of_mem _ (ih h)

theorem mem_collect (items : List α) (distinct : ∀ a ∈ items, ∀ b ∈ items, key a = key b → a = b)
    (x : α) (hx : x ∈ items) : x ∈ collect key items := by
  induction items with
  | nil => simp at hx
  | cons a rest ih =>
    by_cases same : key a = key x
    · rw [← distinct a (by simp) x hx same]
      exact mem_put_self key a _
    · rcases List.mem_cons.mp hx with rfl | hx
      · exact absurd rfl same
      · exact mem_put_of_mem key a x _
          (ih (fun a ha b hb => distinct a (by simp [ha]) b (by simp [hb])) hx) same

theorem eq_of_key_eq (items : List α) (h : (items.map key).Pairwise (· ≠ ·)) (a b : α)
    (ha : a ∈ items) (hb : b ∈ items) (same : key a = key b) : a = b := by
  rw [List.pairwise_map] at h
  induction items with
  | nil => simp at ha
  | cons c rest ih =>
    rw [List.pairwise_cons] at h
    rcases List.mem_cons.mp ha with rfl | ha' <;> rcases List.mem_cons.mp hb with rfl | hb'
    · rfl
    · exact absurd same (h.1 b hb')
    · exact absurd same.symm (h.1 a ha')
    · exact ih h.2 ha' hb'

theorem Ascending.distinct {tags : List Nat} (h : Ascending tags) : tags.Pairwise (· ≠ ·) :=
  h.imp fun lt => Nat.ne_of_lt lt

end Collect

end UnitMemory
