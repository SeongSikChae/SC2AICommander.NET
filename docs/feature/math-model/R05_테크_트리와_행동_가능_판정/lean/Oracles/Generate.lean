import TechTree.Availability
import TechTree.Methods
import Conformance.Oracle

namespace TechTree.Generate

open Conformance (nextSeed)

/-- The `index`-th number below `bound` drawn from `seed`. The low bits of the seed sequence repeat
quickly, so the high ones are used. -/
def draw (seed index bound : Nat) : Nat := (index + 1).repeat nextSeed seed / 2 ^ 32 % bound

/-- A seed for a part of the input, away from the sequence that `draw seed` runs through. The seeds of
successive inputs follow each other in that sequence, so each input starts from a branch too. -/
def branch (seed index : Nat) : Nat := nextSeed ((seed + (index + 1) * 11400714819323198485) % 2 ^ 64)

def drawFrom {α : Type} (seed index : Nat) (values : List α) (fallback : α) : α :=
  values.getD (draw seed index values.length) fallback

def oneIn (seed index bound : Nat) : Bool := draw seed index bound = 0

def rowFrom (rows : List (Target × Method)) (seed index : Nat) : Target × Method :=
  drawFrom seed index rows (.unit 0, { source := 0 })

def anyRow (seed index : Nat) : Target × Method := rowFrom catalog seed index

/-- Methods that depend on the state of the source itself. -/
def pickyRows : List (Target × Method) :=
  catalog.filter fun row => row.2.techLab || row.2.noAddOn || row.2.emptyQueue

/-- Methods whose needed structure has something that can stand in for it. -/
def replaceableRows : List (Target × Method) :=
  catalog.filter fun row => row.2.building.any fun needed => substitutes.any (·.2 = needed)

/-- Methods that take an earlier research. -/
def laterRows : List (Target × Method) := catalog.filter fun row => row.2.upgrade.isSome

def neededKinds : List Nat := (catalog.filterMap (·.2.building)).eraseDups

/-- A method drawn by its needed structure, so that structures that few methods need come as often. -/
def rowByNeed (seed index : Nat) : Target × Method :=
  let needed := drawFrom seed index neededKinds 0
  rowFrom (catalog.filter (·.2.building = some needed)) seed (index + 1)

/-- The structures of one race, from its methods: what a worker (45, 84, 104) or a nydus network
(95) builds, what a structure turns into or adds to itself, and what stands in for those. -/
def structuresOf (rows : List (Target × Method)) : List Nat :=
  let built := rows.filterMap fun row =>
    match row.1 with
    | .unit id => if row.2.emptyQueue || [45, 84, 104, 95].contains row.2.source then some id else none
    | .upgrade _ => none
  (built ++ (substitutes.filter fun pair => built.contains pair.2).map (·.1)).eraseDups

/-- The structures of each race, next to the kinds that take its orders. -/
def races : List (List Nat × List Nat) :=
  [(terranUnits, terranUpgrades), (protossUnits, protossUpgrades), (zergUnits, zergUpgrades)].map
    fun (units, upgrades) => ((units ++ upgrades).map (·.2.source), structuresOf units)

/-- The structures of the race that has the source. -/
def neighbours (source : Nat) : List Nat := ((races.find? (·.1.contains source)).map (·.2)).getD []

/-- Any method, with those that few others resemble drawn more often. -/
def variedRow (seed index : Nat) : Target × Method :=
  match draw seed index 8 with
  | 4 | 5 => rowByNeed seed (index + 1)
  | 0 => rowFrom pickyRows seed (index + 1)
  | 1 | 2 => rowFrom replaceableRows seed (index + 1)
  | 3 => rowFrom laterRows seed (index + 1)
  | _ => anyRow seed (index + 1)

/-- The same number, naming the other sort of target. -/
def twin : Target → Target
  | .unit id => .upgrade id
  | .upgrade id => .unit id

/-- Targets that nothing makes: an egg, a larva, a lone tech lab, the archon, a mule, a sieged tank, and
numbers beyond the data. -/
def unmakeable : List Target :=
  [.unit 0, .unit 103, .unit 151, .unit 5, .unit 141, .unit 268, .unit 32, .unit 100000, .upgrade 0, .upgrade 100000]

def genTarget (seed _size : Nat) : Target :=
  let seed := branch seed 0
  let target := (anyRow seed 1).1
  match draw seed 0 10 with
  | 0 => drawFrom seed 2 unmakeable (.unit 0)
  | 1 => twin target
  | 2 => .unit (draw seed 2 2010)
  | 3 => .upgrade (draw seed 2 306)
  | _ => target

/-- A kind that counts as the needed one: itself, or one that stands in for it. -/
def filler (seed index needed : Nat) : Nat :=
  drawFrom seed index (needed :: (substitutes.filter (·.2 = needed)).map (·.1)) needed

/-- A kind near the needed one that does not have to count for it, or any source when none is near. -/
def lookalike (seed index needed : Nat) : Nat :=
  let near := (substitutes.filter (·.1 = needed)).map (·.2) ++ (substitutes.filter (·.2 = needed)).map (·.1)
  drawFrom seed index near (anyRow seed index).2.source

def genActivity (seed index : Nat) : Activity := drawFrom seed index [.idle, .idle, .queued, .changing] .idle

def genAddOn (seed index : Nat) : AddOn := drawFrom seed index [.absent, .techLab, .reactor] .absent

/-- A unit that can take the order as far as it goes itself, with now and then one thing wrong. -/
def genTaker (m : Method) (seed : Nat) : OwnedUnit :=
  let addOn := if m.techLab then .techLab else if m.noAddOn then .absent else genAddOn seed 0
  let activity := if m.emptyQueue then .idle else drawFrom seed 1 [.idle, .queued] .idle
  let u : OwnedUnit := ⟨0, m.source, true, true, addOn, activity⟩
  match draw seed 2 12 with
  | 0 => { u with completed := false }
  | 1 => { u with powered := false }
  | 2 => { u with activity := .changing }
  | 3 => { u with activity := .queued }
  | 4 => { u with addOn := genAddOn seed 3 }
  | 5 => { u with addOn := if m.techLab then .reactor else .techLab }
  | 6 => { u with kind := lookalike seed 3 m.source }
  | _ => u

/-- Something else the player has. What counts for a needed structure often comes unfinished, without
power or busy, and what is close to it but does not count comes too. So do tech lab structures (5, 37,
39, 41), a unit with the number of the target, and a mothership (10). -/
def genOther (target : Target) (m : Method) (seed : Nat) : OwnedUnit :=
  let row := anyRow seed 0
  let needed := m.building.getD (row.2.building.getD m.source)
  let kind :=
    match draw seed 1 8 with
    | 0 => row.2.source
    | 1 => (row.2.building.getD row.2.source)
    | 2 => lookalike seed 2 needed
    | 3 => drawFrom seed 2 [5, 37, 39, 41] 5
    | 4 => (match target with | .unit id => id | .upgrade id => id)
    | 5 => (drawFrom seed 2 substitutes (0, 0)).1
    | 6 => 10
    | _ => filler seed 2 needed
  ⟨0, kind, !oneIn seed 3 4, !oneIn seed 4 4, genAddOn seed 5, genActivity seed 6⟩

/-- Every finished structure of the same race that does not count for a needed one. They have what the
method asks of its source, except the kind. -/
def genBystanders (m : Method) : List OwnedUnit :=
  ((neighbours m.source).filter fun kind => m.building.all fun needed => !decide (Fills kind needed)).map
    fun kind => ⟨0, kind, true, true, if m.techLab then .techLab else .absent, .idle⟩

/-- Tags far apart, most of them beyond 32 bits, as in the game. -/
def withTags (seed : Nat) (units : List OwnedUnit) : List OwnedUnit :=
  units.mapIdx fun i u => { u with tag := (if oneIn seed 0 6 then 0 else 2 ^ 32) + i * 2 ^ 18 + draw seed (i + 1) 200 + 1 }

theorem distinct_withTags (seed : Nat) (units : List OwnedUnit) : ((withTags seed units).map (·.tag)).Nodup := by
  unfold withTags List.Nodup
  rw [List.pairwise_map, List.pairwise_iff_getElem]
  intro i j hi hj before same
  simp only [List.getElem_mapIdx] at same
  have small (k : Nat) : draw seed k 200 < 200 := Nat.mod_lt _ (by decide)
  have := small (i + 1)
  have := small (j + 1)
  omega

def genUpgrades (seed : Nat) (before : List Nat) : List Nat :=
  before ++ (List.range (draw seed 1 3)).filterMap fun i =>
    match (anyRow seed (i + 2)).1 with
    | .upgrade id => some id
    | .unit _ => none

def genUnderway (seed : Nat) (target : Target) (missing : List Nat) : List Target :=
  let own := match draw seed 0 8 with
    | 0 | 1 => [target]
    | 2 => [twin target]
    | 3 | 4 | 5 => missing.map .upgrade
    | _ => []
  own ++ (List.range (draw seed 1 3)).map fun i => (anyRow seed (i + 2)).1

def situationOf (seed : Nat) (target : Target) (units : List OwnedUnit) (finished : List Nat)
    (underway : List Target) : Situation :=
  ⟨target, withTags seed units, finished, underway, distinct_withTags seed units⟩

/-- The mothership comes often, as the only unit that is limited to one. When every other structure of
the race is there, the method is drawn evenly from the catalog, so that rare methods meet them too. -/
def genSituation (seed size : Nat) : Situation :=
  let seed := branch seed 0
  let crowded := oneIn seed 18 3
  let row :=
    if crowded then anyRow seed 2
    else if oneIn seed 0 12 then rowFrom (catalog.filter (·.1 = .unit 10)) seed 1
    else variedRow seed 1
  let known := row.1
  let m := row.2
  let target := match draw seed 3 24 with
    | 0 => drawFrom seed 15 unmakeable (.unit 0)
    | 1 => twin known
    | _ => known
  let takers := (List.range (drawFrom seed 4 [0, 1, 1, 1, 2, 2, 3] 1)).map fun i => genTaker m (branch seed (i + 10))
  let support := match m.building with
    | some needed =>
      let kind := match draw seed 5 5 with
        | 0 => lookalike seed 6 needed
        | _ => filler seed 6 needed
      if oneIn seed 16 8 then [] else [⟨0, kind, !oneIn seed 7 6, !oneIn seed 8 4, .absent, genActivity seed 9⟩]
    | none => if m.techLab && oneIn seed 5 2 then [⟨0, drawFrom seed 6 [5, 37, 39, 41] 5, true, true, .absent, .idle⟩] else []
  let others := (List.range (draw seed 10 4)).map fun i => genOther known m (branch seed (i + 20))
  let alive := match known with
    | .unit id => if oneIn seed 11 5 then [⟨0, id, !oneIn seed 12 4, true, .absent, .idle⟩] else []
    | .upgrade _ => []
  let bystanders := if crowded then genBystanders m else []
  let support := if bystanders.isEmpty || oneIn seed 19 3 then support else []
  let others := if bystanders.isEmpty then others else bystanders
  let units := (if oneIn seed 13 2 then takers ++ support ++ alive ++ others else others ++ support ++ takers ++ alive).take size
  let done := match known with
    | .upgrade id => if oneIn seed 14 6 then [id] else []
    | .unit id => if oneIn seed 14 10 then [id] else []
  let late := oneIn seed 17 4
  let before := if late then [] else m.upgrade.toList
  let missing := if late then m.upgrade.toList else []
  situationOf (branch seed 1) target units (genUpgrades (branch seed 2) before ++ done)
    (genUnderway (branch seed 3) known missing)

end TechTree.Generate
