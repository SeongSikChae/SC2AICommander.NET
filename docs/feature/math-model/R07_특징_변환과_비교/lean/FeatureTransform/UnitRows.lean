namespace FeatureTransform

inductive UnitList where
  | ownUnits | enemyUnits

structure ListedUnit where
  tag : Nat
  isStructure : Bool
  deriving DecidableEq

/-- The units that one list has to hold. -/
structure Roster where
  list : UnitList
  units : List ListedUnit
  distinct : (units.map (·.tag)).Nodup

/-- A row holds a unit, or it is empty and then its cells are what matters. -/
inductive Row where
  | unit (tag : Nat)
  | empty (cells : List Nat)
  deriving DecidableEq

def rowCount : Nat := 256

def emptyRow : Row := .empty (List.replicate 12 0)

/-- Structures come first, and among equals the smaller tag. -/
def ListedUnit.Precedes (a b : ListedUnit) : Prop :=
  (a.isStructure = true ∧ b.isStructure = false) ∨ (a.isStructure = b.isStructure ∧ a.tag < b.tag)

instance (a b : ListedUnit) : Decidable (a.Precedes b) := by
  unfold ListedUnit.Precedes; infer_instance

def Row.tag? : Row → Option Nat
  | .unit tag => some tag
  | .empty _ => none

/-- The units of the roster whose tags stand in the rows, in the order of the rows. -/
def Roster.placed (r : Roster) (out : List Row) : List ListedUnit :=
  (out.filterMap Row.tag?).filterMap fun tag => r.units.find? (·.tag = tag)

def IsRows (r : Roster) (out : List Row) : Prop :=
  let placed := r.placed out
  out = placed.map (fun u => Row.unit u.tag) ++ List.replicate (rowCount - placed.length) emptyRow ∧
  out.length = rowCount ∧ placed.Pairwise ListedUnit.Precedes ∧
  ∀ u ∈ r.units, u ∉ placed → placed.length = rowCount ∧ ∀ v ∈ placed, v.Precedes u

instance (r : Roster) (out : List Row) : Decidable (IsRows r out) := by
  unfold IsRows; infer_instance

def insertUnit (u : ListedUnit) : List ListedUnit → List ListedUnit
  | [] => [u]
  | v :: rest => if u.Precedes v then u :: v :: rest else v :: insertUnit u rest

def arranged (units : List ListedUnit) : List ListedUnit := units.foldr insertUnit []

def rows (r : Roster) : List Row :=
  let first := (arranged r.units).take rowCount
  first.map (fun u => Row.unit u.tag) ++ List.replicate (rowCount - first.length) emptyRow

theorem perm_insertUnit (u : ListedUnit) (units : List ListedUnit) :
    (insertUnit u units).Perm (u :: units) := by
  induction units with
  | nil => simp [insertUnit]
  | cons v rest ih =>
    unfold insertUnit
    split
    · exact .refl _
    · exact (ih.cons v).trans (.swap u v rest)

theorem perm_arranged (units : List ListedUnit) : (arranged units).Perm units := by
  induction units with
  | nil => simp [arranged]
  | cons u rest ih => exact (perm_insertUnit u _).trans (ih.cons u)

theorem precedes_total (a b : ListedUnit) (h : a.tag ≠ b.tag) (hn : ¬a.Precedes b) :
    b.Precedes a := by
  unfold ListedUnit.Precedes at *
  cases ha : a.isStructure <;> cases hb : b.isStructure <;> simp_all <;> omega

theorem precedes_trans (a b c : ListedUnit) (h : a.Precedes b) (k : b.Precedes c) :
    a.Precedes c := by
  unfold ListedUnit.Precedes at *
  cases ha : a.isStructure <;> cases hb : b.isStructure <;> cases hc : c.isStructure <;>
    simp_all <;> omega

theorem sorted_insertUnit (u : ListedUnit) (units : List ListedUnit)
    (h : units.Pairwise ListedUnit.Precedes) (other : ∀ v ∈ units, u.tag ≠ v.tag) :
    (insertUnit u units).Pairwise ListedUnit.Precedes := by
  induction units with
  | nil => simp [insertUnit]
  | cons v rest ih =>
    have hc := List.pairwise_cons.mp h
    unfold insertUnit
    split
    · rename_i huv
      refine List.pairwise_cons.mpr ⟨fun w hw => ?_, h⟩
      rcases List.mem_cons.mp hw with rfl | hw
      · exact huv
      · exact precedes_trans _ _ _ huv (hc.1 w hw)
    · rename_i huv
      refine List.pairwise_cons.mpr
        ⟨fun w hw => ?_, ih hc.2 fun w hw => other w (List.mem_cons_of_mem _ hw)⟩
      rcases List.mem_cons.mp ((perm_insertUnit u rest).mem_iff.mp hw) with rfl | hw
      · exact precedes_total _ _ (other v List.mem_cons_self) huv
      · exact hc.1 w hw

theorem sorted_arranged (units : List ListedUnit) (h : (units.map (·.tag)).Nodup) :
    (arranged units).Pairwise ListedUnit.Precedes := by
  induction units with
  | nil => exact .nil
  | cons u rest ih =>
    simp only [List.map_cons, List.nodup_cons, List.mem_map, not_exists, not_and] at h
    exact sorted_insertUnit u _ (ih h.2) fun v hv same =>
      h.1 v ((perm_arranged rest).mem_iff.mp hv) same.symm

theorem find_by_tag (units : List ListedUnit) (h : (units.map (·.tag)).Nodup) (u : ListedUnit)
    (hu : u ∈ units) : units.find? (·.tag = u.tag) = some u := by
  induction units with
  | nil => cases hu
  | cons v rest ih =>
    simp only [List.map_cons, List.nodup_cons, List.mem_map, not_exists, not_and] at h
    rcases List.mem_cons.mp hu with rfl | hu
    · simp
    · have : ¬v.tag = u.tag := fun same => h.1 u hu same.symm
      simp [this, ih h.2 hu]

theorem placed_rows (r : Roster) (units : List ListedUnit) (count : Nat)
    (h : ∀ u ∈ units, u ∈ r.units) :
    r.placed (units.map (fun u => Row.unit u.tag) ++ List.replicate count emptyRow) = units := by
  have tags : (units.map (fun u => Row.unit u.tag) ++ List.replicate count emptyRow).filterMap
      Row.tag? = units.map (·.tag) := by
    simp [List.filterMap_append, List.filterMap_map, Function.comp_def, Row.tag?, emptyRow]
  unfold Roster.placed
  rw [tags]
  induction units with
  | nil => rfl
  | cons u rest ih =>
    have rest_tags := ih (fun v hv => h v (List.mem_cons_of_mem _ hv)) (by
      simp [List.filterMap_append, List.filterMap_map, Function.comp_def, Row.tag?, emptyRow])
    simp only [List.map_cons, List.filterMap_cons,
      find_by_tag r.units r.distinct u (h u List.mem_cons_self), rest_tags]

end FeatureTransform

open FeatureTransform in
theorem «R07-R4» : ∀ r : Roster, IsRows r (rows r) := by
  intro r
  have sorted := sorted_arranged r.units r.distinct
  have perm := perm_arranged r.units
  have split := List.take_append_drop rowCount (arranged r.units)
  have placed := placed_rows r ((arranged r.units).take rowCount)
    (rowCount - ((arranged r.units).take rowCount).length)
    fun u hu => perm.mem_iff.mp (List.mem_of_mem_take hu)
  unfold IsRows rows
  simp only [placed]
  refine ⟨trivial, ?_, sorted.sublist (List.take_sublist ..), ?_⟩
  · simp only [List.length_append, List.length_map, List.length_replicate, List.length_take]
    omega
  · intro u hu left_out
    have dropped : u ∈ (arranged r.units).drop rowCount := by
      have := perm.mem_iff.mpr hu
      rw [← split] at this
      exact (List.mem_append.mp this).resolve_left left_out
    rw [← split] at sorted
    refine ⟨?_, fun v hv => (List.pairwise_append.mp sorted).2.2 v hv u dropped⟩
    have := List.length_pos_of_mem dropped
    simp only [List.length_drop, List.length_take] at *
    omega
