import UnitMemory.Basic

namespace UnitMemory

/-- A remembered unit that is not shown, and the snapshot that stands for it. -/
structure Pair where
  tag : Nat
  snapshot : Nat
  deriving DecidableEq

structure SnapshotReading where
  pairs : List Pair
  linked : List Nat
  unidentified : List Snapshot
  deriving DecidableEq

def Snapshot.At (q : Snapshot) (r : Remembered) : Prop := q.side = r.side ∧ q.x = r.x ∧ q.y = r.y

instance (q : Snapshot) (r : Remembered) : Decidable (q.At r) := by unfold Snapshot.At; infer_instance

/-- The snapshot shows the unit `r`: it stands at the unit's place, and of the unseen units remembered there whose
place is not `empty`, `r` was seen last. Of several seen last at the same loop, it shows those of its type. -/
def Step.StandsFor (s : Step) (q : Snapshot) (r : Remembered) : Prop :=
  q.At r ∧ r.place ≠ .empty ∧ ∀ o ∈ s.memory.others, s.Unseen o.tag → o.place ≠ .empty → q.At o →
    o.seen ≤ r.seen ∧ (q.type = r.type ∨ (o.seen = r.seen → o.tag = r.tag))

instance (s : Step) (q : Snapshot) (r : Remembered) : Decidable (s.StandsFor q r) := by
  unfold Step.StandsFor; infer_instance

/-- The snapshot stands for a unit in memory, or did in an earlier observation and has been shown in every one since. -/
def Step.Explained (s : Step) (q : Snapshot) : Prop :=
  q.tag ∈ s.memory.linked ∨ ∃ r ∈ s.memory.others, s.Unseen r.tag ∧ s.StandsFor q r

instance (s : Step) (q : Snapshot) : Decidable (s.Explained q) := by unfold Step.Explained; infer_instance

/-- `pairs` joins each remembered unit that is neither shown nor dead with the snapshot that stands for it. -/
def IsPairs (s : Step) (pairs : List Pair) : Prop :=
  Ascending (pairs.map (·.tag)) ∧
  (∀ p ∈ pairs, ∃ r ∈ s.memory.others, r.tag = p.tag ∧ s.Unseen r.tag ∧
    ∃ q ∈ s.sightings.snapshots, q.tag = p.snapshot ∧ s.StandsFor q r) ∧
  (∀ r ∈ s.memory.others, s.Unseen r.tag → ∀ q ∈ s.sightings.snapshots, s.StandsFor q r →
    ⟨r.tag, q.tag⟩ ∈ pairs)

instance (s : Step) (pairs : List Pair) : Decidable (IsPairs s pairs) := by unfold IsPairs; infer_instance

def IsLinked (s : Step) (linked : List Nat) : Prop :=
  Ascending linked ∧
  (∀ t ∈ linked, ∃ q ∈ s.sightings.snapshots, q.tag = t ∧ s.Explained q) ∧
  (∀ q ∈ s.sightings.snapshots, s.Explained q → q.tag ∈ linked)

instance (s : Step) (linked : List Nat) : Decidable (IsLinked s linked) := by
  unfold IsLinked; infer_instance

def IsUnidentified (s : Step) (unidentified : List Snapshot) : Prop :=
  Ascending (unidentified.map (·.tag)) ∧
  (∀ q ∈ unidentified, q ∈ s.sightings.snapshots ∧ ¬ s.Explained q) ∧
  (∀ q ∈ s.sightings.snapshots, ¬ s.Explained q → q ∈ unidentified)

instance (s : Step) (unidentified : List Snapshot) : Decidable (IsUnidentified s unidentified) := by
  unfold IsUnidentified; infer_instance

def IsSnapshotReading (s : Step) (out : SnapshotReading) : Prop :=
  IsPairs s out.pairs ∧ IsLinked s out.linked ∧ IsUnidentified s out.unidentified

instance (s : Step) (out : SnapshotReading) : Decidable (IsSnapshotReading s out) := by
  unfold IsSnapshotReading; infer_instance

def Step.snapshotOf (s : Step) (r : Remembered) : Option Snapshot :=
  s.sightings.snapshots.find? fun q => decide (s.StandsFor q r)

def Step.pairOf (s : Step) (r : Remembered) : Option Pair := (s.snapshotOf r).map fun q => ⟨r.tag, q.tag⟩

def readSnapshots (s : Step) : SnapshotReading where
  pairs := collect (·.tag) ((s.memory.others.filter fun r => decide (s.Unseen r.tag)).filterMap s.pairOf)
  linked := (s.sightings.snapshots.filter fun q => decide (s.Explained q)).map (·.tag)
  unidentified := s.sightings.snapshots.filter fun q => decide (¬ s.Explained q)

theorem snapshotOf_some (s : Step) (r : Remembered) (q : Snapshot) :
    s.snapshotOf r = some q ↔ q ∈ s.sightings.snapshots ∧ s.StandsFor q r := by
  constructor
  · intro found
    have stands := List.find?_some found
    exact ⟨List.mem_of_find?_eq_some found, by simpa using stands⟩
  · rintro ⟨hq, stands⟩
    cases found : s.snapshotOf r with
    | none => exact absurd (decide_eq_true stands) (List.find?_eq_none.mp found q hq)
    | some p =>
      have hp := List.mem_of_find?_eq_some found
      have stands' : s.StandsFor p r := by
        have stands' := List.find?_some found
        simpa using stands'
      have single := s.valid.2.1.2.2.2.2
      clear found
      generalize s.sightings.snapshots = items at hq hp single
      congr 1
      induction items with
      | nil => simp at hq
      | cons c rest ih =>
        rw [List.pairwise_cons] at single
        have clash : ∀ a ∈ rest, a.At r → c.At r → False := fun a ha h h' =>
          single.1 a ha ⟨h'.1.trans h.1.symm, h'.2.1.trans h.2.1.symm, h'.2.2.trans h.2.2.symm⟩
        rcases List.mem_cons.mp hq with rfl | hq' <;> rcases List.mem_cons.mp hp with rfl | hp'
        · rfl
        · exact (clash p hp' stands'.1 stands.1).elim
        · exact (clash q hq' stands.1 stands'.1).elim
        · exact ih hq' hp' single.2

theorem snapshotOf_none (s : Step) (r : Remembered) :
    s.snapshotOf r = none ↔ ∀ q ∈ s.sightings.snapshots, ¬ s.StandsFor q r := by
  simp [Step.snapshotOf, List.find?_eq_none]

theorem mem_pairs (s : Step) (p : Pair) :
    p ∈ (s.memory.others.filter fun r => decide (s.Unseen r.tag)).filterMap s.pairOf ↔
    ∃ r ∈ s.memory.others, s.Unseen r.tag ∧ ∃ q ∈ s.sightings.snapshots, s.StandsFor q r ∧ p = ⟨r.tag, q.tag⟩ := by
  simp only [List.mem_filterMap, List.mem_filter, decide_eq_true_eq, Step.pairOf, Option.map_eq_some_iff,
    snapshotOf_some]
  constructor
  · rintro ⟨r, ⟨hr, unseen⟩, q, ⟨hq, stands⟩, rfl⟩
    exact ⟨r, hr, unseen, q, hq, stands, rfl⟩
  · rintro ⟨r, hr, unseen, q, hq, stands, rfl⟩
    exact ⟨r, ⟨hr, unseen⟩, q, ⟨hq, stands⟩, rfl⟩

theorem distinct_pairs (s : Step) :
    ∀ a ∈ (s.memory.others.filter fun r => decide (s.Unseen r.tag)).filterMap s.pairOf,
    ∀ b ∈ (s.memory.others.filter fun r => decide (s.Unseen r.tag)).filterMap s.pairOf,
    a.tag = b.tag → a = b := by
  intro a ha b hb same
  obtain ⟨r, hr, _, q, hq, stands, rfl⟩ := (mem_pairs s a).mp ha
  obtain ⟨r', hr', _, q', hq', stands', rfl⟩ := (mem_pairs s b).mp hb
  obtain rfl := eq_of_key_eq _ _ s.valid.1.2.1.distinct r r' hr hr' same
  have := ((snapshotOf_some s r q).mpr ⟨hq, stands⟩).symm.trans ((snapshotOf_some s r q').mpr ⟨hq', stands'⟩)
  rw [Option.some.inj this]

theorem ascending_filter {α : Type} (key : α → Nat) (keep : α → Bool) (items : List α)
    (h : Ascending (items.map key)) : Ascending ((items.filter keep).map key) := by
  rw [Ascending, List.pairwise_map] at h ⊢
  exact h.filter _

end UnitMemory

open UnitMemory in
theorem «R11-R4» : ∀ s : Step, IsSnapshotReading s (readSnapshots s) := by
  intro s
  have ascending := s.valid.2.1.2.2.1
  refine ⟨⟨ascending_collect _ _, fun p hp => ?_, fun r hr unseen q hq stands => ?_⟩,
    ⟨ascending_filter _ _ _ ascending, fun t ht => ?_, fun q hq explained => ?_⟩,
    ⟨ascending_filter _ _ _ ascending, fun q hq => ?_, fun q hq unexplained => ?_⟩⟩
  · obtain ⟨r, hr, unseen, q, hq, stands, rfl⟩ := (mem_pairs s p).mp (mem_of_mem_collect _ _ _ hp)
    exact ⟨r, hr, rfl, unseen, q, hq, rfl, stands⟩
  · exact mem_collect _ _ (distinct_pairs s) _ ((mem_pairs s _).mpr ⟨r, hr, unseen, q, hq, stands, rfl⟩)
  · obtain ⟨q, hq, rfl⟩ := List.mem_map.mp ht
    obtain ⟨hq, explained⟩ := List.mem_filter.mp hq
    exact ⟨q, hq, rfl, of_decide_eq_true explained⟩
  · exact List.mem_map_of_mem (List.mem_filter.mpr ⟨hq, decide_eq_true explained⟩)
  · obtain ⟨hq, unexplained⟩ := List.mem_filter.mp hq
    exact ⟨hq, of_decide_eq_true unexplained⟩
  · exact List.mem_filter.mpr ⟨hq, decide_eq_true unexplained⟩
