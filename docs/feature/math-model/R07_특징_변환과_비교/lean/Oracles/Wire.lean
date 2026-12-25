import Conformance.Oracle
import FeatureTransform.Cell
import FeatureTransform.Scaling
import FeatureTransform.UnitRows
import FeatureTransform.Comparison
import FeatureTransform.Pairing
import FeatureTransform.Splitting

namespace FeatureTransform.Wire

open Conformance (Codec parseNatArg)

def showList {α : Type} (separator : String) (item : α → String) (items : List α) : String :=
  if items.isEmpty then "-" else separator.intercalate (items.map item)

def parseList {α : Type} (separator : String) (item : String → Option α) (s : String) :
    Option (List α) :=
  if s == "-" then some [] else (s.splitOn separator).mapM item

def showNumbers : List Nat → String := showList "," toString

def parseNumbers : String → Option (List Nat) := parseList "," parseNatArg

/-- Only for numbers that are not negative. -/
def showFraction (q : Rat) : String := s!"{q.num}/{q.den}"

def parseFraction (s : String) : Option Rat :=
  match s.splitOn "/" with
  | [numerator, denominator] => do
    let numerator ← parseNatArg numerator
    let denominator ← parseNatArg denominator
    if denominator = 0 then none else some (mkRat numerator denominator)
  | _ => none

def showFlag (b : Bool) : String := if b then "1" else "0"

def parseFlag (s : String) : Option Bool :=
  if s == "1" then some true else if s == "0" then some false else none

def location (left bottom right top : Nat) (x y : Rat) : Option Location :=
  if fits : left < right ∧ right ≤ left + 160 ∧ bottom < top ∧ top ≤ bottom + 160 ∧ 0 ≤ x ∧ 0 ≤ y then
    some ⟨left, bottom, right, top, x, y, fits⟩
  else none

def showLocation (l : Location) : String :=
  s!"{l.left} {l.bottom} {l.right} {l.top} {showFraction l.x} {showFraction l.y}"

def parseLocation (s : String) : Option Location :=
  match s.splitOn " " with
  | [left, bottom, right, top, x, y] => do
    location (← parseNatArg left) (← parseNatArg bottom) (← parseNatArg right) (← parseNatArg top)
      (← parseFraction x) (← parseFraction y)
  | _ => none

def showCell : Option Cell → String
  | none => "outside"
  | some cell => s!"{cell.row} {cell.column}"

def parseCell (s : String) : Option (Option Cell) :=
  if s == "outside" then some none
  else
    match s.splitOn " " with
    | [row, column] => do return some ⟨← parseNatArg row, ← parseNatArg column⟩
    | _ => none

def locationCodec : Codec Location (Option Cell) := ⟨showLocation, parseLocation, parseCell⟩

def fields : List (String × Field) :=
  [("gameLoop", .gameLoop), ("minerals", .minerals), ("vespene", .vespene),
    ("supplyUsed", .supplyUsed), ("supplyCap", .supplyCap), ("workerCount", .workerCount),
    ("mineralRate", .mineralRate), ("vespeneRate", .vespeneRate), ("x", .x), ("y", .y),
    ("loopsSinceSeen", .loopsSinceSeen), ("inProgress", .inProgress), ("ownUnits", .ownUnits),
    ("enemyUnits", .enemyUnits), ("visibility", .visibility)]

def fieldName : Field → String
  | .gameLoop => "gameLoop"
  | .minerals => "minerals"
  | .vespene => "vespene"
  | .supplyUsed => "supplyUsed"
  | .supplyCap => "supplyCap"
  | .workerCount => "workerCount"
  | .mineralRate => "mineralRate"
  | .vespeneRate => "vespeneRate"
  | .x => "x"
  | .y => "y"
  | .loopsSinceSeen => "loopsSinceSeen"
  | .inProgress => "inProgress"
  | .ownUnits => "ownUnits"
  | .enemyUnits => "enemyUnits"
  | .visibility => "visibility"

def quantity (field : Field) (raw : Rat) : Option Quantity :=
  if nonneg : 0 ≤ raw then
    if bounded : if field.isPosition then raw ≤ 160 else raw.den = 1 ∧ raw < 2097152 then
      some ⟨field, raw, nonneg, bounded⟩
    else none
  else none

def scaledQuantity (q : Quantity) (value : Rat) : Option ScaledQuantity :=
  if right : IsScaled q value then some ⟨q, value, right⟩ else none

def showQuantity (q : Quantity) : String := s!"{fieldName q.field} {showFraction q.raw}"

def parseQuantityWords (field raw : String) : Option Quantity := do
  quantity (← fields.lookup field) (← parseFraction raw)

def parseQuantity (s : String) : Option Quantity :=
  match s.splitOn " " with
  | [field, raw] => parseQuantityWords field raw
  | _ => none

def quantityCodec : Codec Quantity Rat := ⟨showQuantity, parseQuantity, parseFraction⟩

def showScaledQuantity (s : ScaledQuantity) : String :=
  s!"{showQuantity s.toQuantity} {showFraction s.value}"

def parseScaledQuantity (s : String) : Option ScaledQuantity :=
  match s.splitOn " " with
  | [field, raw, value] => do scaledQuantity (← parseQuantityWords field raw) (← parseFraction value)
  | _ => none

def scaledQuantityCodec : Codec ScaledQuantity Rat :=
  ⟨showScaledQuantity, parseScaledQuantity, parseFraction⟩

def roster (list : UnitList) (units : List ListedUnit) : Option Roster :=
  if distinct : (units.map (·.tag)).Nodup then some ⟨list, units, distinct⟩ else none

def showListName : UnitList → String
  | .ownUnits => "ownUnits"
  | .enemyUnits => "enemyUnits"

def parseListName (s : String) : Option UnitList :=
  if s == "ownUnits" then some .ownUnits
  else if s == "enemyUnits" then some .enemyUnits
  else none

def showListedUnit (u : ListedUnit) : String := s!"{u.tag}:{showFlag u.isStructure}"

def parseListedUnit (s : String) : Option ListedUnit :=
  match s.splitOn ":" with
  | [tag, isStructure] => do return ⟨← parseNatArg tag, ← parseFlag isStructure⟩
  | _ => none

def showRoster (r : Roster) : String := s!"{showListName r.list} {showList "," showListedUnit r.units}"

def parseRoster (s : String) : Option Roster :=
  match s.splitOn " " with
  | [list, units] => do roster (← parseListName list) (← parseList "," parseListedUnit units)
  | _ => none

def showRow : Row → String
  | .unit tag => toString tag
  | .empty cells => ",".intercalate (cells.map toString)

/-- One number is a tag, and more than one are the cells of an empty row. -/
def parseRow (s : String) : Option Row := do
  match ← (s.splitOn ",").mapM parseNatArg with
  | [] => none
  | [tag] => some (.unit tag)
  | cells => some (.empty cells)

def showRows (rows : List Row) : String := ";".intercalate (rows.map showRow)

def rosterCodec : Codec Roster (List Row) :=
  ⟨showRoster, parseRoster, fun s => (s.splitOn ";").mapM parseRow⟩

def showOption {α : Type} (item : α → String) : Option α → String
  | none => "-"
  | some value => item value

def parseOption {α : Type} (item : String → Option α) (s : String) : Option (Option α) :=
  if s == "-" then some none else (item s).map some

def showStats (s : Stats) : String :=
  showNumbers [s.minerals, s.vespene, s.supplyUsed, s.supplyCap, s.workerCount, s.mineralRate,
    s.vespeneRate]

def parseStats (s : String) : Option Stats := do
  match ← parseNumbers s with
  | [minerals, vespene, supplyUsed, supplyCap, workerCount, mineralRate, vespeneRate] =>
    some ⟨minerals, vespene, supplyUsed, supplyCap, workerCount, mineralRate, vespeneRate⟩
  | _ => none

def parsePosition (s : String) : Option (Rat × Rat) := do
  match ← (s.splitOn ",").mapM parseFraction with
  | [x, y] => some (x, y)
  | _ => none

def parseVitals (s : String) : Option Vitals := do
  match ← (s.splitOn ",").mapM parseFraction with
  | [health, shield, energy] => some ⟨health, shield, energy⟩
  | _ => none

def showUnitValues (u : UnitValues) : String :=
  ":".intercalate [toString u.tag, toString u.kind,
    showOption (fun p => s!"{showFraction p.1},{showFraction p.2}") u.position,
    showFlag u.isCompleted, showFraction u.buildProgress,
    showOption (fun v => ",".intercalate ([v.health, v.shield, v.energy].map showFraction)) u.vitals,
    toString u.loopsSinceSeen]

def parseUnitValues (s : String) : Option UnitValues :=
  match s.splitOn ":" with
  | [tag, kind, position, isCompleted, buildProgress, vitals, loopsSinceSeen] => do
    return ⟨← parseNatArg tag, ← parseNatArg kind, ← parseOption parsePosition position,
      ← parseFlag isCompleted, ← parseFraction buildProgress, ← parseOption parseVitals vitals,
      ← parseNatArg loopsSinceSeen⟩
  | _ => none

def showSparse : Sparse → String := showList "," fun entry => s!"{entry.1}={entry.2}"

def parseSparse : String → Option Sparse := parseList "," fun s =>
  match s.splitOn "=" with
  | [index, value] => do return (← parseNatArg index, ← parseNatArg value)
  | _ => none

/-- For values that are 0 or 1: the indexes of those that are 1. -/
def showMarked (values : Sparse) : String := showNumbers (values.map (·.1))

def parseMarked (s : String) : Option Sparse := do return (← parseNumbers s).map fun index => (index, 1)

def showFeatures (f : Features) : String :=
  " ".intercalate [toString f.gameLoop, showOption showStats f.stats, toString f.ownRace,
    toString f.enemyRace, showFlag f.visionKnown, showFlag f.ordersKnown,
    showList ";" showUnitValues f.ownUnits, showList ";" showUnitValues f.enemyUnits,
    showSparse f.inProgress, showMarked f.finished, showSparse f.ownLayer, showSparse f.enemyLayer,
    showMarked f.resources, showSparse f.visibility]

def parseFeatures (s : String) : Option Features :=
  match s.splitOn " " with
  | [gameLoop, stats, ownRace, enemyRace, visionKnown, ordersKnown, ownUnits, enemyUnits, inProgress,
      finished, ownLayer, enemyLayer, resources, visibility] => do
    return { gameLoop := ← parseNatArg gameLoop, stats := ← parseOption parseStats stats,
             ownRace := ← parseNatArg ownRace, enemyRace := ← parseNatArg enemyRace,
             visionKnown := ← parseFlag visionKnown, ordersKnown := ← parseFlag ordersKnown,
             ownUnits := ← parseList ";" parseUnitValues ownUnits,
             enemyUnits := ← parseList ";" parseUnitValues enemyUnits,
             inProgress := ← parseSparse inProgress, finished := ← parseMarked finished,
             ownLayer := ← parseSparse ownLayer, enemyLayer := ← parseSparse enemyLayer,
             resources := ← parseMarked resources, visibility := ← parseSparse visibility }
  | _ => none

def comparison (tracker : Features) (before : Option Features) (current : Features)
    (after : Option Features) : Option Comparison :=
  if h : tracker.IsWellFormed ∧ current.IsWellFormed ∧
      (∀ f ∈ before, f.IsWellFormed ∧ f.gameLoop + 1 = current.gameLoop) ∧
      ∀ f ∈ after, f.IsWellFormed ∧ f.gameLoop = current.gameLoop + 1 then
    some ⟨tracker, before, current, after, h⟩
  else none

def showComparison (c : Comparison) : String :=
  "|".intercalate [showFeatures c.tracker, showOption showFeatures c.before, showFeatures c.current,
    showOption showFeatures c.after]

def parseComparison (s : String) : Option Comparison :=
  match s.splitOn "|" with
  | [tracker, before, current, after] => do
    comparison (← parseFeatures tracker) (← parseOption parseFeatures before)
      (← parseFeatures current) (← parseOption parseFeatures after)
  | _ => none

def showReport (r : Report) : String :=
  showList ";" (fun t : Tally => s!"{t.name} {t.same} {t.different} {t.notCompared}") r.tallies ++
    "|" ++ showList "," (fun d : String × Nat => s!"{d.1}:{d.2}") r.differences

def parseTally (s : String) : Option Tally :=
  match s.splitOn " " with
  | [name, same, different, notCompared] => do
    return ⟨name, ← parseNatArg same, ← parseNatArg different, ← parseNatArg notCompared⟩
  | _ => none

def parseDifference (s : String) : Option (String × Nat) :=
  match s.splitOn ":" with
  | [name, index] => do return (name, ← parseNatArg index)
  | _ => none

def parseReport (s : String) : Option Report :=
  match s.splitOn "|" with
  | [tallies, differences] => do
    return ⟨← parseList ";" parseTally tallies, ← parseList "," parseDifference differences⟩
  | _ => none

def comparisonCodec : Codec Comparison Report := ⟨showComparison, parseComparison, parseReport⟩

def recording (events : List Nat) (actions : List Action) (samples : List Nat)
    (horizon last : Nat) : Option Recording :=
  if events_ordered : events.Pairwise (· ≤ ·) then
    if actions_ordered : (actions.map (·.loop)).Pairwise (· ≤ ·) then
      if horizon_pos : 0 < horizon then
        some ⟨events, actions, samples, horizon, last, events_ordered, actions_ordered, horizon_pos⟩
      else none
    else none
  else none

def showAction (a : Action) : String := s!"{a.loop}:{a.number}"

def parseAction (s : String) : Option Action :=
  match s.splitOn ":" with
  | [loop, number] => do return ⟨← parseNatArg loop, ← parseNatArg number⟩
  | _ => none

def showRecording (r : Recording) : String :=
  s!"{showNumbers r.events} {showList "," showAction r.actions} {showNumbers r.samples} \
    {r.horizon} {r.last}"

def parseRecording (s : String) : Option Recording :=
  match s.splitOn " " with
  | [events, actions, samples, horizon, last] => do
    recording (← parseNumbers events) (← parseList "," parseAction actions) (← parseNumbers samples)
      (← parseNatArg horizon) (← parseNatArg last)
  | _ => none

def showPair (p : Pair) : String :=
  s!"{p.sample} {p.applied} {(p.answer.map showAction).getD "none"}"

def parsePair (s : String) : Option Pair :=
  match s.splitOn " " with
  | [sample, applied, answer] => do
    let answer ← if answer == "none" then some none else (parseAction answer).map some
    return ⟨← parseNatArg sample, ← parseNatArg applied, answer⟩
  | _ => none

def showPairs : List Pair → String := showList ";" showPair

def recordingCodec : Codec Recording (List Pair) :=
  ⟨showRecording, parseRecording, parseList ";" parsePair⟩

def collection (training validation test : Nat) (numbers : List Nat) : Option Collection :=
  if shared : 0 < training + validation + test then
    some ⟨training, validation, test, numbers, shared⟩
  else none

def showCollection (c : Collection) : String :=
  s!"{c.training} {c.validation} {c.test} {showNumbers c.numbers}"

def parseCollection (s : String) : Option Collection :=
  match s.splitOn " " with
  | [training, validation, test, numbers] => do
    collection (← parseNatArg training) (← parseNatArg validation) (← parseNatArg test)
      (← parseNumbers numbers)
  | _ => none

def showSplit (s : Split) : String :=
  "|".intercalate ([s.training, s.validation, s.test].map showNumbers)

def parseSplit (s : String) : Option Split := do
  match ← (s.splitOn "|").mapM parseNumbers with
  | [training, validation, test] => some ⟨training, validation, test⟩
  | _ => none

def collectionCodec : Codec Collection Split := ⟨showCollection, parseCollection, parseSplit⟩

end FeatureTransform.Wire
