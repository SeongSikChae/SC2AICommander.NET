import BuildingPlacement.Basic

namespace BuildingPlacement

/-- A new building, the cells that can be built on, and the buildings already there. -/
structure Room where
  buildable : Grid
  building : Footprint
  others : List Footprint

def Footprint.Overlaps (f g : Footprint) : Prop := ∃ c, f.Covers c ∧ g.Covers c

theorem Footprint.overlaps_iff (f g : Footprint) :
    (f.x - f.size < g.x + g.size ∧ g.x - g.size < f.x + f.size ∧
      f.y - f.size < g.y + g.size ∧ g.y - g.size < f.y + f.size) ↔ f.Overlaps g := by
  have := f.positive; have := f.aligned; have := g.positive; have := g.aligned
  simp only [Footprint.Overlaps, Footprint.Covers]
  constructor
  · intro h
    exact ⟨⟨max ((f.x - f.size) / 2) ((g.x - g.size) / 2), max ((f.y - f.size) / 2) ((g.y - g.size) / 2)⟩, by
      simp only; omega⟩
  · rintro ⟨c, h⟩; omega

instance (f g : Footprint) : Decidable (f.Overlaps g) := decidable_of_iff _ (f.overlaps_iff g)

def IsRoomy (r : Room) (out : Bool) : Prop :=
  out = true ↔
    (∀ c, r.building.Covers c → r.buildable.holds c = true) ∧ ∀ other ∈ r.others, ¬ r.building.Overlaps other

instance (r : Room) (out : Bool) : Decidable (IsRoomy r out) := by unfold IsRoomy; infer_instance

def isRoomy (r : Room) : Bool :=
  r.buildable.holdsAll r.building && r.others.all fun other => !decide (r.building.Overlaps other)

end BuildingPlacement

open BuildingPlacement in
theorem «R04-R2» : ∀ r : Room, IsRoomy r (isRoomy r) := by
  intro r
  simp [IsRoomy, isRoomy, Grid.holdsAll_iff]
