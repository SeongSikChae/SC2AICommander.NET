import BuildingPlacement.Creep
import BuildingPlacement.Expansion
import BuildingPlacement.Occupied
import BuildingPlacement.Power
import BuildingPlacement.Room
import BuildingPlacement.TownHall
import Conformance.Oracle

namespace BuildingPlacement.Wire

open Conformance (Codec parseNatArg)

def showList {α : Type} (item : α → String) (items : List α) : String :=
  if items.isEmpty then "-" else ";".intercalate (items.map item)

def parseList {α : Type} (item : String → Option α) (s : String) : Option (List α) :=
  if s == "-" then some [] else (s.splitOn ";").mapM item

def parseInt (s : String) : Option Int :=
  match s.splitOn "-" with
  | [digits] => (parseNatArg digits).map fun n => n
  | ["", digits] => (parseNatArg digits).map fun n => -n
  | _ => none

def parseBool (s : String) : Option Bool :=
  if s == "true" then some true else if s == "false" then some false else none

def showCell (c : Cell) : String := s!"{c.x} {c.y}"

def parseCell (s : String) : Option Cell :=
  match s.splitOn " " with
  | [x, y] => do return ⟨← parseInt x, ← parseInt y⟩
  | _ => none

def showFootprint (f : Footprint) : String := s!"{f.x} {f.y} {f.size}"

def parseFootprint (s : String) : Option Footprint :=
  match s.splitOn " " with
  | [x, y, size] => do
    let x ← parseInt x
    let y ← parseInt y
    let size ← parseNatArg size
    if positive : 0 < size then
      if aligned : (x - size) % 2 = 0 ∧ (y - size) % 2 = 0 then some ⟨x, y, size, positive, aligned⟩ else none
    else none
  | _ => none

def showGrid (g : Grid) : String :=
  let bits := g.cells.foldl (fun bits value => bits.push (if value then '1' else '0')) ""
  s!"{g.width} {g.height} {if bits.isEmpty then "-" else bits}"

def parseGrid (s : String) : Option Grid :=
  match s.splitOn " " with
  | [_, _, ""] => none
  | [width, height, bits] => do
    let width ← parseNatArg width
    let height ← parseNatArg height
    let bits := if bits == "-" then "" else bits
    if bits.all fun bit => bit == '0' || bit == '1' then
      let cells := bits.foldl (fun cells bit => cells.push (bit == '1')) #[]
      if sized : cells.size = width * height then some ⟨width, height, cells, sized⟩ else none
    else none
  | _ => none

def showRoom (r : Room) : String :=
  s!"{showGrid r.buildable}|{showFootprint r.building}|{showList showFootprint r.others}"

def parseRoom (s : String) : Option Room :=
  match s.splitOn "|" with
  | [buildable, building, others] => do
    return ⟨← parseGrid buildable, ← parseFootprint building, ← parseList parseFootprint others⟩
  | _ => none

def showRule : CreepRule → String
  | .needed => "needed"
  | .forbidden => "forbidden"
  | .ignored => "ignored"

def parseRule (s : String) : Option CreepRule :=
  if s == "needed" then some .needed else if s == "forbidden" then some .forbidden
  else if s == "ignored" then some .ignored else none

def showCreepSite (s : CreepSite) : String := s!"{showRule s.rule}|{showGrid s.creep}|{showFootprint s.building}"

def parseCreepSite (s : String) : Option CreepSite :=
  match s.splitOn "|" with
  | [rule, creep, building] => do return ⟨← parseRule rule, ← parseGrid creep, ← parseFootprint building⟩
  | _ => none

def showSource (s : PowerSource) : String := s!"{s.x} {s.y} {s.range} {s.level} {s.reachesUp}"

def parseSource (s : String) : Option PowerSource :=
  match s.splitOn " " with
  | [x, y, range, level, reachesUp] => do
    return ⟨← parseInt x, ← parseInt y, ← parseNatArg range, ← parseNatArg level, ← parseBool reachesUp⟩
  | _ => none

def showPowerSite (p : PowerSite) : String := s!"{p.x} {p.y} {p.level}|{showList showSource p.sources}"

def parsePowerSite (s : String) : Option PowerSite :=
  match s.splitOn "|" with
  | [place, sources] => do
    let sources ← parseList parseSource sources
    match place.splitOn " " with
    | [x, y, level] => do return ⟨← parseInt x, ← parseInt y, ← parseNatArg level, sources⟩
    | _ => none
  | _ => none

def showKind : ResourceKind → String
  | .mineral => "mineral"
  | .geyser => "geyser"

def parseKind (s : String) : Option ResourceKind :=
  if s == "mineral" then some .mineral else if s == "geyser" then some .geyser else none

def showResource (r : Resource) : String := s!"{showKind r.kind} {r.x} {r.y}"

def parseResource (s : String) : Option Resource :=
  match s.splitOn " " with
  | [kind, x, y] => do
    let kind ← parseKind kind
    let x ← parseInt x
    let y ← parseInt y
    if aligned : (x - kind.width) % 2 = 0 ∧ (y - kind.height) % 2 = 0 then some ⟨kind, x, y, aligned⟩ else none
  | _ => none

def showTownHall (t : TownHall) : String := s!"{t.x} {t.y}"

def parseTownHall (s : String) : Option TownHall :=
  match s.splitOn " " with
  | [x, y] => do
    let x ← parseInt x
    let y ← parseInt y
    if aligned : x % 2 = 1 ∧ y % 2 = 1 then some ⟨x, y, aligned⟩ else none
  | _ => none

def showTownHallSite (s : TownHallSite) : String :=
  s!"{showTownHall s.townHall}|{showList showResource s.resources}"

def parseTownHallSite (s : String) : Option TownHallSite :=
  match s.splitOn "|" with
  | [townHall, resources] => do return ⟨← parseTownHall townHall, ← parseList parseResource resources⟩
  | _ => none

def showGroups (groups : List (List Resource)) : String :=
  if groups.isEmpty then "-" else "/".intercalate (groups.map (showList showResource))

def parseGroups (s : String) : Option (List (List Resource)) :=
  if s == "-" then some [] else do
    let groups ← (s.splitOn "/").mapM (parseList parseResource)
    if groups.any List.isEmpty then none else some groups

def showField (f : Field) : String := s!"{showGrid f.buildable}|{showGroups f.groups}"

def parseField (s : String) : Option Field :=
  match s.splitOn "|" with
  | [buildable, groups] => do return ⟨← parseGrid buildable, ← parseGroups groups⟩
  | _ => none

def showPlace : Option TownHall → String
  | none => "none"
  | some t => showTownHall t

def parsePlace (s : String) : Option (Option TownHall) :=
  if s == "none" then some none else (parseTownHall s).map some

def occupiedCodec : Codec Footprint (List Cell) := ⟨showFootprint, parseFootprint, parseList parseCell⟩

def roomCodec : Codec Room Bool := ⟨showRoom, parseRoom, parseBool⟩

def creepCodec : Codec CreepSite Bool := ⟨showCreepSite, parseCreepSite, parseBool⟩

def powerCodec : Codec PowerSite Bool := ⟨showPowerSite, parsePowerSite, parseBool⟩

def townHallCodec : Codec TownHallSite Bool := ⟨showTownHallSite, parseTownHallSite, parseBool⟩

def expansionCodec : Codec Field (List (Option TownHall)) := ⟨showField, parseField, parseList parsePlace⟩

end BuildingPlacement.Wire
