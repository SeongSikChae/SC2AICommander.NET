import Conformance.Oracle
import ProductionTiming.Finish
import ProductionTiming.Progress
import ProductionTiming.Schedule

namespace ProductionTiming.Wire

open Conformance (Codec parseNatArg)

def showList {α : Type} (item : α → String) (items : List α) : String :=
  if items.isEmpty then "-" else ";".intercalate (items.map item)

def parseList {α : Type} (item : String → Option α) (s : String) : Option (List α) :=
  if s == "-" then some [] else (s.splitOn ";").mapM item

def showPace : Pace → String
  | .boosted => "boosted"
  | .halted => "halted"

def parsePace (s : String) : Option Pace :=
  if s == "boosted" then some .boosted else if s == "halted" then some .halted else none

def showSpan (s : Span) : String := s!"{showPace s.pace} {s.after} {s.last}"

def parseSpan (s : String) : Option Span :=
  match s.splitOn " " with
  | [pace, after, last] => do
    let span : Span := ⟨← parseNatArg after, ← parseNatArg last, ← parsePace pace⟩
    if span.after < span.last then some span else none
  | _ => none

/-- Whether every span begins no earlier than the one before it ends. -/
def areApart : List Span → Bool
  | [] => true
  | s :: rest => rest.head?.all (s.last ≤ ·.after) && areApart rest

def parseSpans (s : String) : Option (List Span) := do
  let spans ← parseList parseSpan s
  if areApart spans then some spans else none

def showItem (i : Item) : String := s!"{i.loop} {i.done} {i.total}|{showList showSpan i.spans}"

def parseItem (s : String) : Option Item :=
  match s.splitOn "|" with
  | [numbers, spans] => do
    let spans ← parseSpans spans
    match numbers.splitOn " " with
    | [loop, done, total] => do
      let loop ← parseNatArg loop
      let done ← parseNatArg done
      let total ← parseNatArg total
      if h : done < total then some ⟨spans, loop, done, total, h⟩ else none
    | _ => none
  | _ => none

def showMoment (m : Moment) : String := s!"{m.loop}|{showItem m.item}"

def parseMoment (s : String) : Option Moment :=
  match s.splitOn "|" with
  | loop :: item => do
    let loop ← parseNatArg loop
    let item ← parseItem ("|".intercalate item)
    if h : item.loop ≤ loop ∨ item.done = 0 then some ⟨item, loop, h⟩ else none
  | _ => none

def showProgress (p : Progress) : String := s!"{p.done} {p.total}"

def parseProgress (s : String) : Option Progress :=
  match s.splitOn " " with
  | [done, total] => do return ⟨← parseNatArg done, ← parseNatArg total⟩
  | _ => none

def showCancelled : Option Nat → String
  | none => "-"
  | some loop => toString loop

def parseCancelled (s : String) : Option (Option Nat) :=
  if s == "-" then some none else (parseNatArg s).map some

def showOrder (o : Order) : String := s!"{o.issued} {o.earliest} {o.total} {showCancelled o.cancelled}"

def parseOrder (s : String) : Option Order :=
  match s.splitOn " " with
  | [issued, earliest, total, cancelled] => do
    let issued ← parseNatArg issued
    let earliest ← parseNatArg earliest
    let total ← parseNatArg total
    let cancelled ← parseCancelled cancelled
    if h : 0 < total then
      if cancelled.all (issued < ·) then some ⟨issued, earliest, total, cancelled, h⟩ else none
    else none
  | _ => none

def areInOrder : List Order → Bool
  | [] => true
  | o :: rest => rest.head?.all (o.issued ≤ ·.issued) && areInOrder rest

def showQueue (q : Queue) : String :=
  s!"{if q.reactor then "reactor" else "plain"}|{showList showSpan q.spans}|{showList showOrder q.orders}"

def parseReactor (s : String) : Option Bool :=
  if s == "reactor" then some true else if s == "plain" then some false else none

def parseQueue (s : String) : Option Queue :=
  match s.splitOn "|" with
  | [reactor, spans, orders] => do
    let orders ← parseList parseOrder orders
    let reactor ← parseReactor reactor
    let spans ← parseSpans spans
    if areInOrder orders then some ⟨reactor, spans, orders⟩ else none
  | _ => none

def showOutcome : Outcome → String
  | .rejected => "rejected"
  | .withdrawn => "withdrawn"
  | .aborted start => s!"aborted {start}"
  | .finished start finish => s!"finished {start} {finish}"

def parseOutcome (s : String) : Option Outcome :=
  match s.splitOn " " with
  | ["rejected"] => some .rejected
  | ["withdrawn"] => some .withdrawn
  | ["aborted", start] => do return .aborted (← parseNatArg start)
  | ["finished", start, finish] => do return .finished (← parseNatArg start) (← parseNatArg finish)
  | _ => none

def showQueues (queues : List Queue) : String := "/".intercalate (queues.map showQueue)

def showOutcomes (outs : List (List Outcome)) : String := "/".intercalate (outs.map (showList showOutcome))

def finishCodec : Codec Item Nat := ⟨showItem, parseItem, parseNatArg⟩

def progressCodec : Codec Moment Progress := ⟨showMoment, parseMoment, parseProgress⟩

def scheduleCodec : Codec (List Queue) (List (List Outcome)) :=
  ⟨showQueues, fun s => (s.splitOn "/").mapM parseQueue, fun s => (s.splitOn "/").mapM (parseList parseOutcome)⟩

end ProductionTiming.Wire
