namespace BuildingPlacement

/-- Positions and the range are in 1/4096 of a cell. -/
structure PowerSource where
  x : Int
  y : Int
  range : Nat
  level : Nat
  reachesUp : Bool

/-- The center of a building and the power sources around it. -/
structure PowerSite where
  x : Int
  y : Int
  level : Nat
  sources : List PowerSource

def PowerSource.Reaches (s : PowerSource) (p : PowerSite) : Prop :=
  (p.x - s.x) ^ 2 + (p.y - s.y) ^ 2 < (s.range : Int) ^ 2 ∧ (p.level ≤ s.level ∨ s.reachesUp = true)

instance (s : PowerSource) (p : PowerSite) : Decidable (s.Reaches p) := by
  unfold PowerSource.Reaches; infer_instance

def IsPowered (p : PowerSite) (out : Bool) : Prop := out = true ↔ ∃ s ∈ p.sources, s.Reaches p

instance (p : PowerSite) (out : Bool) : Decidable (IsPowered p out) := by unfold IsPowered; infer_instance

def isPowered (p : PowerSite) : Bool := p.sources.any fun s => s.Reaches p

end BuildingPlacement

open BuildingPlacement in
theorem «R04-R4» : ∀ p : PowerSite, IsPowered p (isPowered p) := by
  intro p
  simp [IsPowered, isPowered]
