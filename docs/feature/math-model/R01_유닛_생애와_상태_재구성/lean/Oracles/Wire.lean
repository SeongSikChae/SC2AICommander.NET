import Conformance.Oracle
import UnitLifecycle.Tally
import UnitLifecycle.Unmatched
import UnitLifecycle.Diff

namespace UnitLifecycle.Wire

open Conformance (Codec parseNatArg)

def showList {α : Type} (item : α → String) (items : List α) : String :=
  if items.isEmpty then "-" else ";".intercalate (items.map item)

def parseList {α : Type} (item : String → Option α) (s : String) : Option (List α) :=
  if s == "-" then some [] else (s.splitOn ";").mapM item

def showFlag (b : Bool) : String := if b then "1" else "0"

def parseFlag (s : String) : Option Bool :=
  if s == "1" then some true else if s == "0" then some false else none

def showChange : Change → String
  | .born t o => s!"born {t} {o}"
  | .init t o => s!"init {t} {o}"
  | .done => "done"
  | .died => "died"
  | .typeChange t => s!"type {t}"
  | .ownerChange o => s!"owner {o}"

def parseChange : List String → Option Change
  | ["born", t, o] => do return .born (← parseNatArg t) (← parseNatArg o)
  | ["init", t, o] => do return .init (← parseNatArg t) (← parseNatArg o)
  | ["done"] => some .done
  | ["died"] => some .died
  | ["type", t] => do return .typeChange (← parseNatArg t)
  | ["owner", o] => do return .ownerChange (← parseNatArg o)
  | _ => none

def showEvent (e : Event) : String := s!"{e.loop} {e.tag} {showChange e.change}"

def parseEvent (s : String) : Option Event :=
  match s.splitOn " " with
  | loop :: tag :: change =>
    do return ⟨← parseNatArg loop, ← parseNatArg tag, ← parseChange change⟩
  | _ => none

def showUnit (u : LiveUnit) : String := s!"{u.tag} {u.type} {u.owner} {showFlag u.complete}"

def parseUnit (s : String) : Option LiveUnit :=
  match s.splitOn " " with
  | [tag, type, owner, complete] =>
    do return ⟨← parseNatArg tag, ← parseNatArg type, ← parseNatArg owner, ← parseFlag complete⟩
  | _ => none

def showTally (r : Tally) : String := s!"{r.owner} {r.type} {showFlag r.complete} {r.count}"

def parseTally (s : String) : Option Tally :=
  match s.splitOn " " with
  | [owner, type, complete, count] =>
    do return ⟨← parseNatArg owner, ← parseNatArg type, ← parseFlag complete, ← parseNatArg count⟩
  | _ => none

def showQuery (q : Query) : String := s!"{q.loop}|{showList showEvent q.events}"

def parseQuery (s : String) : Option Query :=
  match s.splitOn "|" with
  | [loop, events] => do
    let loop ← parseNatArg loop
    let events ← parseList parseEvent events
    if h : (events.map (·.loop)).Pairwise (· ≤ ·) then some ⟨events, h, loop⟩ else none
  | _ => none

def showState (s : State) : String := showList showUnit s.units

def parseState (s : String) : Option State := do
  let units ← parseList parseUnit s
  if h : Ascending (units.map (·.tag)) then some ⟨units, h⟩ else none

def showMoments (m : Moments) : String := s!"{showState m.before}|{showState m.after}"

def parseMoments (s : String) : Option Moments :=
  match s.splitOn "|" with
  | [before, after] => do return ⟨← parseState before, ← parseState after⟩
  | _ => none

def showTags : List Nat → String := showList toString

def showDiff (d : Diff) : String :=
  s!"{showTags d.created}|{showTags d.died}|{showTags d.completed}"

def parseDiff (s : String) : Option Diff :=
  match s.splitOn "|" with
  | [created, died, completed] =>
    do return ⟨← parseList parseNatArg created, ← parseList parseNatArg died,
      ← parseList parseNatArg completed⟩
  | _ => none

def stateAtCodec : Codec Query (List LiveUnit) := ⟨showQuery, parseQuery, parseList parseUnit⟩

def tallyCodec : Codec State (List Tally) := ⟨showState, parseState, parseList parseTally⟩

def unmatchedCodec : Codec Query (List Event) := ⟨showQuery, parseQuery, parseList parseEvent⟩

def diffCodec : Codec Moments Diff := ⟨showMoments, parseMoments, parseDiff⟩

end UnitLifecycle.Wire
