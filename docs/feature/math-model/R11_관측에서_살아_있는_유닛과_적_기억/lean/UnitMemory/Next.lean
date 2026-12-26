import UnitMemory.Read
import UnitMemory.Own
import UnitMemory.Others

namespace UnitMemory

def Memory.empty : Memory := ⟨[], [], []⟩

theorem valid_empty : Memory.empty.Valid := by decide

/-- The memory after an observation. -/
def Step.next (s : Step) : Memory := ⟨ownUnits s, otherUnits s, (readSnapshots s).linked⟩

def Remembered.live (r : Remembered) : LiveUnit := ⟨r.tag, r.type, r.owner, r.complete⟩

/-- The live units of all sides, the way two moments are compared. -/
def Memory.units (m : Memory) : List LiveUnit := collect (·.tag) (m.own ++ m.others.map (·.live))

theorem ascending_units (m : Memory) : Ascending (m.units.map (·.tag)) := ascending_collect _ _

theorem mem_units (m : Memory) (h : m.Valid) (u : LiveUnit) :
    u ∈ m.units ↔ u ∈ m.own ∨ ∃ r ∈ m.others, r.live = u := by
  have parts : u ∈ m.own ++ m.others.map (·.live) ↔ u ∈ m.own ∨ ∃ r ∈ m.others, r.live = u := by
    simp only [List.mem_append, List.mem_map]
  rw [← parts]
  refine ⟨mem_of_mem_collect _ _ _, mem_collect _ _ (fun a ha b hb same => ?_) _⟩
  rcases List.mem_append.mp ha with ha | ha <;> rcases List.mem_append.mp hb with hb | hb
  · exact eq_of_key_eq _ _ h.1.distinct a b ha hb same
  · obtain ⟨r, hr, rfl⟩ := List.mem_map.mp hb
    exact absurd same (h.2.2.1 a ha r hr)
  · obtain ⟨r, hr, rfl⟩ := List.mem_map.mp ha
    exact absurd same.symm (h.2.2.1 b hb r hr)
  · obtain ⟨r, hr, rfl⟩ := List.mem_map.mp ha
    obtain ⟨r', hr', rfl⟩ := List.mem_map.mp hb
    rw [eq_of_key_eq _ _ h.2.1.distinct r r' hr hr' same]

/-- What is read from an observation can be applied to the memory it was read with. -/
theorem valid_sightings (r : Reading) : (sightings r).Valid := by
  obtain ⟨⟨dead, _⟩, ⟨shown, _⟩, ⟨snapshots, only, _⟩⟩ := «R11-R1» r
  refine ⟨dead, shown, snapshots, fun q hq => ?_, ?_⟩
  · obtain ⟨l, hl, isSnapshot, rfl⟩ := only q hq
    exact r.valid.2.2.2.1 l hl isSnapshot
  · have apart : ∀ a ∈ r.lines.filter (·.isSnapshot), ∀ b ∈ r.lines.filter (·.isSnapshot),
        a.side = b.side ∧ a.x = b.x ∧ a.y = b.y → a.tag = b.tag := by
      have h := r.valid.2.2.2.2
      generalize r.lines.filter (·.isSnapshot) = items at h
      induction items with
      | nil => simp
      | cons c rest ih =>
        rw [List.pairwise_cons] at h
        intro a ha b hb same
        rcases List.mem_cons.mp ha with rfl | ha' <;> rcases List.mem_cons.mp hb with rfl | hb'
        · rfl
        · exact absurd same (h.1 b hb')
        · exact absurd ⟨same.1.symm, same.2.1.symm, same.2.2.symm⟩ (h.1 a ha')
        · exact ih h.2 a ha' b hb' same
    have ordered := snapshots
    rw [Ascending, List.pairwise_map] at ordered
    refine List.Pairwise.imp_of_mem (fun hp hq lt same => ?_) ordered
    obtain ⟨l, hl, hs, rfl⟩ := only _ hp
    obtain ⟨l', hl', hs', rfl⟩ := only _ hq
    exact Nat.ne_of_lt lt (apart l (List.mem_filter.mpr ⟨hl, hs⟩) l' (List.mem_filter.mpr ⟨hl', hs'⟩) same)

/-- The next observation can be applied to the memory after this one. -/
theorem valid_next (s : Step) : s.next.Valid ∧ ∀ r ∈ s.next.others, r.seen ≤ s.loop := by
  obtain ⟨own, fromOwn, _, _⟩ := «R11-R2» s
  obtain ⟨others, fromOthers, _, _⟩ := «R11-R3» s
  obtain ⟨_, ⟨linked, _⟩, _⟩ := «R11-R4» s
  refine ⟨⟨own, others, fun u hu r hr same => ?_, fun r hr => ?_, linked⟩, fun r hr => ?_⟩
  · rcases (fromOwn u hu).2 with ⟨v, hv, isOwn, rfl⟩ | ⟨unseen, hu⟩ <;>
      rcases (fromOthers r hr).2 with ⟨w, hw, foreign, rfl⟩ | ⟨unseen', o, ho, tag, _⟩
    · obtain rfl := eq_of_key_eq _ _ s.valid.2.1.2.1.distinct v w hv hw same
      exact foreign isOwn
    · exact unseen' ⟨v, hv, same⟩
    · exact unseen ⟨w, hw, same.symm⟩
    · exact s.valid.1.2.2.1 u hu o ho (same.trans tag.symm)
  · rcases (fromOthers r hr).2 with ⟨w, _, foreign, rfl⟩ | ⟨_, o, ho, _, keeps⟩
    · exact foreign
    · have := s.valid.1.2.2.2.1 o ho
      rcases keeps with ⟨_, _, _, rfl⟩ | ⟨_, _, ⟨_, rfl⟩ | ⟨_, _, rfl⟩⟩ <;> exact this
  · rcases (fromOthers r hr).2 with ⟨w, _, _, rfl⟩ | ⟨_, o, ho, _, keeps⟩
    · exact Nat.le_refl _
    · have := s.valid.2.2 o ho
      rcases keeps with ⟨_, _, _, rfl⟩ | ⟨_, _, ⟨_, rfl⟩ | ⟨_, _, rfl⟩⟩ <;> exact this

end UnitMemory
