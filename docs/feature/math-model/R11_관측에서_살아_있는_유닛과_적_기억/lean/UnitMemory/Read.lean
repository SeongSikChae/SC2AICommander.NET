import UnitMemory.Basic

namespace UnitMemory

/-- How the observation shows the line. -/
inductive Display where
  | visible
  | hidden
  | snapshot
  | placeholder

/-- A unit line as the game reports it. `progress` is missing for some hidden units. -/
structure UnitLine where
  tag : Nat
  display : Display
  side : Side
  type : Nat
  owner : Nat
  progress : Option Rat
  x : Rat
  y : Rat

def UnitLine.isUnit (l : UnitLine) : Bool :=
  match l.display with
  | .visible => l.tag != 0
  | .hidden => l.tag != 0
  | .snapshot => false
  | .placeholder => false

def UnitLine.isSnapshot (l : UnitLine) : Bool :=
  match l.display with
  | .visible => false
  | .hidden => false
  | .snapshot => l.tag != 0
  | .placeholder => false

def UnitLine.snapshot (l : UnitLine) : Snapshot :=
  ⟨l.tag, l.side, l.type, (l.progress.map fun p => decide (1 ≤ p)).getD true, l.x, l.y⟩

/-- The part of a reported tag that the replay's tracker events use as well. -/
def unitTag (tag : Nat) : Nat := tag % 2 ^ 32

/-- An observation as reported, the memory before it and the number of the opposing player. -/
structure Reading where
  opponent : Nat
  memory : Memory
  dead : List Nat
  lines : List UnitLine
  valid : memory.Valid ∧
    ((lines.filter (·.isUnit)).map fun l => unitTag l.tag).Pairwise (· ≠ ·) ∧
    ((lines.filter (·.isSnapshot)).map (·.tag)).Pairwise (· ≠ ·) ∧
    (∀ l ∈ lines, l.isSnapshot = true → l.side ≠ .own) ∧
    (lines.filter (·.isSnapshot)).Pairwise fun a b => ¬(a.side = b.side ∧ a.x = b.x ∧ a.y = b.y)

def Reading.OwnerIs (r : Reading) (l : UnitLine) (owner : Nat) : Prop :=
  if l.side = .enemy ∧ l.owner = 0 then
    (∃ m ∈ r.memory.others, m.tag = unitTag l.tag ∧ m.side = .enemy ∧ owner = m.owner) ∨
    ((∀ m ∈ r.memory.others, m.tag = unitTag l.tag → m.side ≠ .enemy) ∧ owner = r.opponent)
  else owner = l.owner

instance (r : Reading) (l : UnitLine) (owner : Nat) : Decidable (r.OwnerIs l owner) := by
  unfold Reading.OwnerIs; infer_instance

def Reading.CompleteIs (r : Reading) (l : UnitLine) (complete : Bool) : Prop :=
  (∃ p ∈ l.progress, complete = decide (1 ≤ p)) ∨
  (l.progress = none ∧
    ((∃ m ∈ r.memory.others, m.tag = unitTag l.tag ∧ complete = m.complete) ∨
     (∃ u ∈ r.memory.own, u.tag = unitTag l.tag ∧ complete = u.complete) ∨
     ((∀ m ∈ r.memory.others, m.tag ≠ unitTag l.tag) ∧ (∀ u ∈ r.memory.own, u.tag ≠ unitTag l.tag) ∧
       complete = true)))

instance (r : Reading) (l : UnitLine) (complete : Bool) : Decidable (r.CompleteIs l complete) := by
  unfold Reading.CompleteIs; infer_instance

/-- `v` is what the line `l` says about a unit. -/
def Reading.Shows (r : Reading) (l : UnitLine) (v : Sighting) : Prop :=
  v.tag = unitTag l.tag ∧ v.side = l.side ∧ v.type = l.type ∧ v.x = l.x ∧ v.y = l.y ∧
  r.OwnerIs l v.owner ∧ r.CompleteIs l v.complete

instance (r : Reading) (l : UnitLine) (v : Sighting) : Decidable (r.Shows l v) := by
  unfold Reading.Shows; infer_instance

def IsSightings (r : Reading) (out : Sightings) : Prop :=
  (Ascending out.dead ∧ (∀ t ∈ out.dead, ∃ d ∈ r.dead, unitTag d = t) ∧ (∀ d ∈ r.dead, unitTag d ∈ out.dead)) ∧
  (Ascending (out.shown.map (·.tag)) ∧
    (∀ v ∈ out.shown, ∃ l ∈ r.lines, l.isUnit = true ∧ r.Shows l v) ∧
    (∀ l ∈ r.lines, l.isUnit = true → ∃ v ∈ out.shown, r.Shows l v)) ∧
  (Ascending (out.snapshots.map (·.tag)) ∧
    (∀ q ∈ out.snapshots, ∃ l ∈ r.lines, l.isSnapshot = true ∧ q = l.snapshot) ∧
    (∀ l ∈ r.lines, l.isSnapshot = true → l.snapshot ∈ out.snapshots))

instance (r : Reading) (out : Sightings) : Decidable (IsSightings r out) := by
  unfold IsSightings; infer_instance

def Reading.ownerOf (r : Reading) (l : UnitLine) : Nat :=
  if l.side = .enemy ∧ l.owner = 0 then
    ((r.memory.others.find? fun m => decide (m.tag = unitTag l.tag ∧ m.side = .enemy)).map (·.owner)).getD
      r.opponent
  else l.owner

def Reading.completeOf (r : Reading) (l : UnitLine) : Bool :=
  match l.progress with
  | some p => decide (1 ≤ p)
  | none =>
    match r.memory.others.find? fun m => m.tag == unitTag l.tag with
    | some m => m.complete
    | none => ((r.memory.own.find? fun u => u.tag == unitTag l.tag).map (·.complete)).getD true

def Reading.sighting (r : Reading) (l : UnitLine) : Sighting :=
  ⟨unitTag l.tag, l.side, l.type, r.ownerOf l, r.completeOf l, l.x, l.y⟩

def sightings (r : Reading) : Sightings where
  dead := collect id (r.dead.map unitTag)
  shown := collect (·.tag) ((r.lines.filter (·.isUnit)).map r.sighting)
  snapshots := collect (·.tag) ((r.lines.filter (·.isSnapshot)).map (·.snapshot))

theorem ownerIs_ownerOf (r : Reading) (l : UnitLine) : r.OwnerIs l (r.ownerOf l) := by
  unfold Reading.OwnerIs Reading.ownerOf
  split
  · cases found : r.memory.others.find? fun m => decide (m.tag = unitTag l.tag ∧ m.side = .enemy) with
    | none =>
      refine .inr ⟨fun m hm ht hs => ?_, rfl⟩
      have := List.find?_eq_none.mp found m hm
      simp [ht, hs] at this
    | some m =>
      have hp := List.find?_some found
      rw [decide_eq_true_eq] at hp
      exact .inl ⟨m, List.mem_of_find?_eq_some found, hp.1, hp.2, rfl⟩
  · rfl

theorem completeIs_completeOf (r : Reading) (l : UnitLine) : r.CompleteIs l (r.completeOf l) := by
  unfold Reading.CompleteIs Reading.completeOf
  cases hp : l.progress with
  | some p => exact .inl ⟨p, rfl, rfl⟩
  | none =>
    refine .inr ⟨rfl, ?_⟩
    dsimp only
    cases found : r.memory.others.find? fun m => m.tag == unitTag l.tag with
    | some m =>
      exact .inl ⟨m, List.mem_of_find?_eq_some found, by simpa using List.find?_some found, rfl⟩
    | none =>
      have absent := List.find?_eq_none.mp found
      cases foundOwn : r.memory.own.find? fun u => u.tag == unitTag l.tag with
      | some u =>
        exact .inr (.inl ⟨u, List.mem_of_find?_eq_some foundOwn, by simpa using List.find?_some foundOwn, rfl⟩)
      | none =>
        have absentOwn := List.find?_eq_none.mp foundOwn
        exact .inr (.inr ⟨fun m hm => by simpa using absent m hm, fun u hu => by simpa using absentOwn u hu, rfl⟩)

theorem shows_sighting (r : Reading) (l : UnitLine) : r.Shows l (r.sighting l) :=
  ⟨rfl, rfl, rfl, rfl, rfl, ownerIs_ownerOf r l, completeIs_completeOf r l⟩

/-- Mapping keeps items with different keys apart. -/
theorem distinct_map {α β : Type} (key : β → Nat) (f : α → β) (items : List α)
    (h : (items.map fun a => key (f a)).Pairwise (· ≠ ·)) :
    ∀ a ∈ items.map f, ∀ b ∈ items.map f, key a = key b → a = b := by
  intro a ha b hb same
  obtain ⟨a', ha', rfl⟩ := List.mem_map.mp ha
  obtain ⟨b', hb', rfl⟩ := List.mem_map.mp hb
  rw [eq_of_key_eq (fun a => key (f a)) items h a' b' ha' hb' same]

end UnitMemory

open UnitMemory in
theorem «R11-R1» : ∀ r : Reading, IsSightings r (sightings r) := by
  intro r
  refine ⟨⟨?_, fun t ht => ?_, fun d hd => ?_⟩, ⟨ascending_collect _ _, fun v hv => ?_, fun l hl hu => ?_⟩,
    ⟨ascending_collect _ _, fun q hq => ?_, fun l hl hs => ?_⟩⟩
  · have h := ascending_collect id (r.dead.map unitTag)
    rwa [List.map_id] at h
  · obtain ⟨d, hd, rfl⟩ := List.mem_map.mp (mem_of_mem_collect _ _ _ ht)
    exact ⟨d, hd, rfl⟩
  · exact mem_collect id _ (fun _ _ _ _ h => h) _ (List.mem_map_of_mem hd)
  · obtain ⟨l, hl, rfl⟩ := List.mem_map.mp (mem_of_mem_collect _ _ _ hv)
    obtain ⟨hl, hu⟩ := List.mem_filter.mp hl
    exact ⟨l, hl, hu, shows_sighting r l⟩
  · exact ⟨r.sighting l, mem_collect (fun v : Sighting => v.tag) _
      (distinct_map (fun v : Sighting => v.tag) r.sighting _ r.valid.2.1) _
      (List.mem_map_of_mem (List.mem_filter.mpr ⟨hl, hu⟩)), shows_sighting r l⟩
  · obtain ⟨l, hl, rfl⟩ := List.mem_map.mp (mem_of_mem_collect _ _ _ hq)
    obtain ⟨hl, hs⟩ := List.mem_filter.mp hl
    exact ⟨l, hl, hs, rfl⟩
  · exact mem_collect (fun q : Snapshot => q.tag) _
      (distinct_map (fun q : Snapshot => q.tag) UnitLine.snapshot _ r.valid.2.2.1) _ (List.mem_map_of_mem (List.mem_filter.mpr ⟨hl, hs⟩))
