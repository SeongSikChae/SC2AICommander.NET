import BuildingPlacement.Basic

namespace BuildingPlacement

/-- `out` lists the covered cells, each once, in any order. -/
def IsOccupied (f : Footprint) (out : List Cell) : Prop := out.Nodup ∧ ∀ c, c ∈ out ↔ f.Covers c

def occupied (f : Footprint) : List Cell :=
  (List.range f.size).flatMap fun (row : Nat) => (List.range f.size).map fun (column : Nat) =>
    ⟨(f.x - f.size) / 2 + column, (f.y - f.size) / 2 + row⟩

theorem mem_occupied (f : Footprint) (c : Cell) : c ∈ occupied f ↔ f.Covers c := by
  obtain ⟨x, y, size, positive, aligned⟩ := f
  obtain ⟨cx, cy⟩ := c
  simp only [occupied, Footprint.Covers, List.mem_flatMap, List.mem_map, List.mem_range, Cell.mk.injEq] at *
  constructor
  · rintro ⟨row, hr, column, hc, hx, hy⟩; omega
  · intro h
    exact ⟨(cy - (y - size) / 2).toNat, by omega, (cx - (x - size) / 2).toNat, by omega, by omega, by omega⟩

theorem nodup_occupied (f : Footprint) : (occupied f).Nodup := by
  unfold occupied List.Nodup
  rw [List.pairwise_flatMap]
  constructor
  · intro row _
    rw [List.pairwise_map]
    exact List.nodup_range.imp fun different same => different (by simp only [Cell.mk.injEq] at same; omega)
  · refine List.nodup_range.imp fun different a ha b hb same => ?_
    simp only [List.mem_map] at ha hb
    obtain ⟨_, _, rfl⟩ := ha
    obtain ⟨_, _, rfl⟩ := hb
    exact different (by simp only [Cell.mk.injEq] at same; omega)

theorem length_occupied (f : Footprint) : (occupied f).length = f.size * f.size := by
  simp [occupied, List.length_flatMap, List.map_const', List.sum_replicate_nat]

theorem isOccupied_iff {f : Footprint} {out : List Cell} (count : out.length = f.size * f.size) :
    ((∀ c ∈ out, f.Covers c) ∧ out.Nodup) ↔ IsOccupied f out := by
  constructor
  · rintro ⟨covered, nodup⟩
    refine ⟨nodup, fun c => ⟨covered c, fun covers => Decidable.byContradiction fun missing => ?_⟩⟩
    have more := (List.nodup_cons.mpr ⟨missing, nodup⟩).length_le_of_subset (l₂ := occupied f) fun d member => by
      rcases List.mem_cons.mp member with rfl | member
      · exact (mem_occupied f _).mpr covers
      · exact (mem_occupied f d).mpr (covered d member)
    rw [length_occupied, List.length_cons, count] at more
    omega
  · rintro ⟨nodup, same⟩
    exact ⟨fun c member => (same c).mp member, nodup⟩

theorem IsOccupied.length {f : Footprint} {out : List Cell} (h : IsOccupied f out) :
    out.length = f.size * f.size := by
  rw [← length_occupied]
  exact ((List.perm_ext_iff_of_nodup h.1 (nodup_occupied f)).mpr fun c => by rw [h.2, mem_occupied]).length_eq

/-- A wrong count is turned down before any cells are compared. -/
instance (f : Footprint) (out : List Cell) : Decidable (IsOccupied f out) :=
  if count : out.length = f.size * f.size then decidable_of_iff _ (isOccupied_iff count)
  else isFalse fun h => count h.length

end BuildingPlacement

open BuildingPlacement in
theorem «R04-R1» : ∀ f : Footprint, IsOccupied f (occupied f) :=
  fun f => ⟨nodup_occupied f, mem_occupied f⟩
