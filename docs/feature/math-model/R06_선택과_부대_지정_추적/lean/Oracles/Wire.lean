import Conformance.Oracle
import SelectionTracking.Recipients
import SelectionTracking.MaskBits
import SelectionTracking.OutOfRange

namespace SelectionTracking.Wire

open Conformance (Codec parseNatArg)

def showNumbers (numbers : List Nat) : String :=
  if numbers.isEmpty then "-" else ",".intercalate (numbers.map toString)

def parseNumbers (s : String) : Option (List Nat) :=
  if s == "-" then some [] else (s.splitOn ",").mapM parseNatArg

def showList {α : Type} (item : α → String) (items : List α) : String :=
  if items.isEmpty then "-" else ";".intercalate (items.map item)

def parseList {α : Type} (item : String → Option α) (s : String) : Option (List α) :=
  if s == "-" then some [] else (s.splitOn ";").mapM item

def parseGroup (s : String) : Option (Fin 10) := do
  let group ← parseNatArg s
  if h : group < 10 then some ⟨group, h⟩ else none

def showRemoval : Removal → String
  | .drop positions => s!"drop {showNumbers positions}"
  | .keep positions => s!"keep {showNumbers positions}"

def parseRemoval (kind positions : String) : Option Removal := do
  let positions ← parseNumbers positions
  if kind == "drop" then some (.drop positions)
  else if kind == "keep" then some (.keep positions)
  else none

def showEvent : Event → String
  | .select removal added => s!"select {showRemoval removal} {showNumbers added}"
  | .set group => s!"set {group}"
  | .append group removal => s!"append {group} {showRemoval removal}"
  | .recall group removal => s!"recall {group} {showRemoval removal}"
  | .clear group => s!"clear {group}"
  | .setAndSteal group => s!"setAndSteal {group}"
  | .appendAndSteal group removal => s!"appendAndSteal {group} {showRemoval removal}"

def parseEventWords : List String → Option Event
  | ["select", kind, positions, added] =>
    do return .select (← parseRemoval kind positions) (← parseNumbers added)
  | ["set", group] => do return .set (← parseGroup group)
  | ["append", group, kind, positions] =>
    do return .append (← parseGroup group) (← parseRemoval kind positions)
  | ["recall", group, kind, positions] =>
    do return .recall (← parseGroup group) (← parseRemoval kind positions)
  | ["clear", group] => do return .clear (← parseGroup group)
  | ["setAndSteal", group] => do return .setAndSteal (← parseGroup group)
  | ["appendAndSteal", group, kind, positions] =>
    do return .appendAndSteal (← parseGroup group) (← parseRemoval kind positions)
  | _ => none

def showEntry : Entry → String
  | .change event => showEvent event
  | .command alive => s!"command {showNumbers alive}"

def parseEntry (s : String) : Option Entry :=
  match s.splitOn " " with
  | ["command", alive] => do return .command (← parseNumbers alive)
  | words => do return .change (← parseEventWords words)

def showEvents : List Event → String := showList showEvent

def parseEvents : String → Option (List Event) := parseList fun s => parseEventWords (s.splitOn " ")

def showBoard (board : Board) : String :=
  "|".intercalate (showNumbers board.selection :: board.groups.toList.map showNumbers)

def parseBoard (s : String) : Option Board := do
  match ← (s.splitOn "|").mapM parseNumbers with
  | [] => none
  | selection :: groups =>
    if h : groups.length = 10 then some ⟨selection, ⟨groups.toArray, by simp [h]⟩⟩ else none

/-- `-` already stands for one command that nobody received, so no command at all is `none`. -/
def showRecipients (lists : List (List Nat)) : String :=
  if lists.isEmpty then "none" else ";".intercalate (lists.map showNumbers)

def parseRecipients (s : String) : Option (List (List Nat)) :=
  if s == "none" then some [] else (s.splitOn ";").mapM parseNumbers

def showSource : MaskSource → String
  | .selectionDelta => "selectionDelta"
  | .controlGroup => "controlGroup"

def parseSource (s : String) : Option MaskSource :=
  if s == "selectionDelta" then some .selectionDelta
  else if s == "controlGroup" then some .controlGroup
  else none

def showMask (mask : Mask) : String := s!"{showSource mask.source} {mask.length} {mask.value}"

def parseMask (s : String) : Option Mask :=
  match s.splitOn " " with
  | [source, length, value] => do
    let source ← parseSource source
    let length ← parseNatArg length
    let value ← parseNatArg value
    if h : value < 2 ^ length then some ⟨source, length, value, h⟩ else none
  | _ => none

def boardCodec : Codec (List Event) Board := ⟨showEvents, parseEvents, parseBoard⟩

def recipientsCodec : Codec (List Entry) (List (List Nat)) :=
  ⟨showList showEntry, parseList parseEntry, parseRecipients⟩

def maskCodec : Codec Mask (List Nat) := ⟨showMask, parseMask, parseNumbers⟩

def outOfRangeCodec : Codec (List Event) (List Nat) := ⟨showEvents, parseEvents, parseNumbers⟩

end SelectionTracking.Wire
