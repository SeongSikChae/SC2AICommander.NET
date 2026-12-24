import TechTree.Availability
import TechTree.Methods
import Conformance.Oracle

namespace TechTree.Wire

open Conformance (Codec parseNatArg)

def showList {α : Type} (item : α → String) (items : List α) : String :=
  if items.isEmpty then "-" else ";".intercalate (items.map item)

def parseList {α : Type} (item : String → Option α) (s : String) : Option (List α) :=
  if s == "-" then some [] else (s.splitOn ";").mapM item

def parseBool (s : String) : Option Bool :=
  if s == "true" then some true else if s == "false" then some false else none

def showTarget : Target → String
  | .unit id => s!"unit {id}"
  | .upgrade id => s!"upgrade {id}"

def parseTarget (s : String) : Option Target :=
  match s.splitOn " " with
  | ["unit", id] => (parseNatArg id).map .unit
  | ["upgrade", id] => (parseNatArg id).map .upgrade
  | _ => none

def showNeed : Option Nat → String
  | none => "none"
  | some id => toString id

def parseNeed (s : String) : Option (Option Nat) :=
  if s == "none" then some none else (parseNatArg s).map some

def showMethod (m : Method) : String :=
  s!"{m.source} {m.count} {m.consumes} {showNeed m.building} {showNeed m.upgrade} {m.techLab} {m.noAddOn} {m.emptyQueue} {m.unique}"

def parseMethod (s : String) : Option Method :=
  match s.splitOn " " with
  | [source, count, consumes, building, upgrade, techLab, noAddOn, emptyQueue, unique] => do
    return {
      source := ← parseNatArg source, count := ← parseNatArg count, consumes := ← parseBool consumes,
      building := ← parseNeed building, upgrade := ← parseNeed upgrade, techLab := ← parseBool techLab,
      noAddOn := ← parseBool noAddOn, emptyQueue := ← parseBool emptyQueue, unique := ← parseBool unique }
  | _ => none

def showAddOn : AddOn → String
  | .absent => "absent"
  | .techLab => "techLab"
  | .reactor => "reactor"

def parseAddOn (s : String) : Option AddOn :=
  if s == "absent" then some .absent else if s == "techLab" then some .techLab
  else if s == "reactor" then some .reactor else none

def showActivity : Activity → String
  | .idle => "idle"
  | .queued => "queued"
  | .changing => "changing"

def parseActivity (s : String) : Option Activity :=
  if s == "idle" then some .idle else if s == "queued" then some .queued
  else if s == "changing" then some .changing else none

def showUnit (u : OwnedUnit) : String :=
  s!"{u.tag} {u.kind} {u.completed} {u.powered} {showAddOn u.addOn} {showActivity u.activity}"

def parseUnit (s : String) : Option OwnedUnit :=
  match s.splitOn " " with
  | [tag, kind, completed, powered, addOn, activity] => do
    return ⟨← parseNatArg tag, ← parseNatArg kind, ← parseBool completed, ← parseBool powered, ← parseAddOn addOn,
      ← parseActivity activity⟩
  | _ => none

def showSituation (s : Situation) : String :=
  s!"{showTarget s.target}|{showList showUnit s.units}|{showList toString s.finished}|{showList showTarget s.underway}"

def parseSituation (s : String) : Option Situation :=
  match s.splitOn "|" with
  | [target, units, finished, underway] => do
    let target ← parseTarget target
    let units ← parseList parseUnit units
    let finished ← parseList parseNatArg finished
    let underway ← parseList parseTarget underway
    if distinct : (units.map (·.tag)).Nodup then some ⟨target, units, finished, underway, distinct⟩ else none
  | _ => none

def methodsCodec : Codec Target (List Method) := ⟨showTarget, parseTarget, parseList parseMethod⟩

def takersCodec : Codec Situation (List Nat) := ⟨showSituation, parseSituation, parseList parseNatArg⟩

end TechTree.Wire
