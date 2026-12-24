import BuildingPlacement.Basic

namespace BuildingPlacement

inductive CreepRule where
  | needed
  | forbidden
  | ignored

structure CreepSite where
  rule : CreepRule
  creep : Grid
  building : Footprint

def CreepSite.Allowed (s : CreepSite) : Prop :=
  match s.rule with
  | .needed => ∀ c, s.building.Covers c → s.creep.holds c = true
  | .forbidden => ∀ c, s.building.Covers c → s.creep.holds c = false
  | .ignored => True

def allowsCreep (s : CreepSite) : Bool :=
  match s.rule with
  | .needed => s.creep.holdsAll s.building
  | .forbidden => s.creep.allCovered s.building fun c => !s.creep.holds c
  | .ignored => true

theorem allowsCreep_iff (s : CreepSite) : allowsCreep s = true ↔ s.Allowed := by
  obtain ⟨rule, creep, building⟩ := s
  cases rule with
  | needed => exact creep.holdsAll_iff building
  | forbidden =>
    simp only [allowsCreep, CreepSite.Allowed, Grid.allCovered_iff, Bool.not_eq_true']
    refine ⟨fun h c covers => ?_, fun h c covers _ => h c covers⟩
    cases value : creep.holds c with
    | false => rfl
    | true => rw [← value]; exact h c covers (Grid.inside_of_holds value)
  | ignored => simp [allowsCreep, CreepSite.Allowed]

instance (s : CreepSite) : Decidable s.Allowed := decidable_of_iff _ (allowsCreep_iff s)

def IsCreepAllowed (s : CreepSite) (out : Bool) : Prop := out = true ↔ s.Allowed

instance (s : CreepSite) (out : Bool) : Decidable (IsCreepAllowed s out) := by
  unfold IsCreepAllowed; infer_instance

end BuildingPlacement

open BuildingPlacement in
theorem «R04-R3» : ∀ s : CreepSite, IsCreepAllowed s (allowsCreep s) := allowsCreep_iff
