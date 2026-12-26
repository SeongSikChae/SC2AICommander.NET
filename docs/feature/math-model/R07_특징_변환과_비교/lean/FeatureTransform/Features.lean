namespace FeatureTransform

structure Stats where
  minerals : Nat
  vespene : Nat
  supplyUsed : Nat
  supplyCap : Nat
  workerCount : Nat
  mineralRate : Nat
  vespeneRate : Nat

/-- Parts of the full amount, each from 0 to 1. -/
structure Vitals where
  health : Rat
  shield : Rat
  energy : Rat

structure UnitValues where
  tag : Nat
  kind : Nat
  position : Option (Rat × Rat)
  isCompleted : Bool
  buildProgress : Rat
  vitals : Option Vitals
  loopsSinceSeen : Nat

/-- The values of an indexed list that are not 0, with their indexes. -/
abbrev Sparse := List (Nat × Nat)

def Sparse.at (values : Sparse) (index : Nat) : Nat := (values.lookup index).getD 0

/-- The model input of one loop before scaling, with the units that its rows hold. What is `none`, or
stands behind a flag that is false, is not known. The index of a map cell is `row * 80 + column`. -/
structure Features where
  gameLoop : Nat
  stats : Option Stats
  ownRace : Nat
  enemyRace : Nat
  visionKnown : Bool
  ordersKnown : Bool
  ownUnits : List UnitValues
  enemyUnits : List UnitValues
  inProgress : Sparse
  finished : Sparse
  ownLayer : Sparse
  enemyLayer : Sparse
  resources : Sparse
  visibility : Sparse

/-- One value of one side. `absent` is a value of a unit that the side does not have. -/
inductive Side where
  | absent
  | unknown
  | known (value : Rat)

def knownIf (known : Bool) (value : Rat) : Side := if known then .known value else .unknown

def ofOption : Option Rat → Side
  | none => .unknown
  | some value => .known value

def toRat (b : Bool) : Rat := if b then 1 else 0

/-- The action numbers of the targets whose work in progress is known without orders: units that
come from a cocoon, and all buildings except Lair, Hive, GreaterSpire, PlanetaryFortress,
OrbitalCommand and WarpGate. -/
def knownWithoutOrders : List Nat :=
  [1, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 18, 19, 20, 21, 22, 23, 35, 36, 37, 38, 39, 40, 41,
    42, 43, 44, 45, 46, 47, 48, 61, 62, 63, 64, 65, 66, 67, 68, 69, 70, 71, 72, 73, 86, 88, 92, 100,
    101, 102, 106, 107]

def Features.stat (f : Features) (value : Stats → Nat) : Side :=
  ofOption (f.stats.map fun s => (value s : Rat))

def Features.enemyRaceSide (f : Features) : Side := knownIf (f.enemyRace != 0) f.enemyRace

def Features.inProgressSide (f : Features) (index : Nat) : Side :=
  knownIf (f.ordersKnown || knownWithoutOrders.contains index) (f.inProgress.at index)

/-- A unit without a position is in no cell, so then the counts of the layer are not the real ones. -/
def Features.ownLayerSide (f : Features) (index : Nat) : Side :=
  knownIf (f.ownUnits.all (·.position.isSome)) (f.ownLayer.at index)

def Features.enemyLayerSide (f : Features) (index : Nat) : Side :=
  knownIf f.visionKnown (f.enemyLayer.at index)

def Features.visibilitySide (f : Features) (index : Nat) : Side :=
  knownIf f.visionKnown (f.visibility.at index)

def Features.resourceSide (f : Features) (index : Nat) : Side := .known (f.resources.at index)

/-- How an observation counts when the tracker has or has not a resource in the cell. A resource out
of sight that the tracker no longer has may be an old picture. -/
def Features.resourceSideAgainst (f tracker : Features) (index : Nat) : Side :=
  if tracker.resources.at index = 0 ∧ f.resources.at index ≠ 0 ∧ f.visibility.at index ≠ 2 then .unknown
  else f.resourceSide index

def unitSide (units : List UnitValues) (value : UnitValues → Side) (tag : Nat) : Side :=
  match units.find? (·.tag = tag) with
  | none => .absent
  | some u => value u

def Features.enemySide (f : Features) (value : UnitValues → Side) (tag : Nat) : Side :=
  if f.visionKnown then unitSide f.enemyUnits value tag else .unknown

/-- The values of a unit with their names and how far two of them may lie apart. -/
def unitValues : List (String × Rat × (UnitValues → Side)) :=
  [("kind", 0, fun u => .known u.kind),
    ("x", 1 / 2, fun u => ofOption (u.position.map (·.1))),
    ("y", 1 / 2, fun u => ofOption (u.position.map (·.2))),
    ("isCompleted", 0, fun u => .known (toRat u.isCompleted)),
    ("buildProgress", 12 / 1000, fun u => .known u.buildProgress),
    ("health", 0, fun u => ofOption (u.vitals.map (·.health))),
    ("shield", 0, fun u => ofOption (u.vitals.map (·.shield))),
    ("energy", 0, fun u => ofOption (u.vitals.map (·.energy))),
    ("loopsSinceSeen", 0, fun u => .known u.loopsSinceSeen)]

end FeatureTransform
