import Conformance.Oracle
import ResourceLedger.Run
import ResourceLedger.OrderCost
import ResourceLedger.Refund
import ResourceLedger.Affordable
import ResourceLedger.SupplyVerdict

namespace ResourceLedger.Wire

open Conformance (Codec parseNatArg)

def showList {α : Type} (item : α → String) (items : List α) : String :=
  if items.isEmpty then "-" else ";".intercalate (items.map item)

def parseList {α : Type} (item : String → Option α) (s : String) : Option (List α) :=
  if s == "-" then some [] else (s.splitOn ";").mapM item

def showResources (r : Resources) : String := s!"{r.minerals} {r.vespene}"

def parseResources : List String → Option Resources
  | [minerals, vespene] => do return ⟨← parseNatArg minerals, ← parseNatArg vespene⟩
  | _ => none

def showSupply (s : Supply) : String := s!"{s.used} {s.provided}"

def parseSupply : List String → Option Supply
  | [used, provided] => do return ⟨← parseNatArg used, ← parseNatArg provided⟩
  | _ => none

def showAccount (a : Account) : String := s!"{showResources a.funds} {showSupply a.supply}"

def parseAccount (fields : List String) : Option Account := do
  return ⟨← parseResources (fields.take 2), ← parseSupply (fields.drop 2)⟩

def showEvent : Event → String
  | .income amount => s!"income {showResources amount}"
  | .spend amount => s!"spend {showResources amount}"
  | .refund amount => s!"refund {showResources amount}"
  | .occupy used => s!"occupy {used}"
  | .restore used => s!"restore {used}"
  | .complete provided => s!"complete {provided}"
  | .lose used provided => s!"lose {used} {provided}"

def parseEvent (s : String) : Option Event :=
  match s.splitOn " " with
  | "income" :: amount => do return .income (← parseResources amount)
  | "spend" :: amount => do return .spend (← parseResources amount)
  | "refund" :: amount => do return .refund (← parseResources amount)
  | ["occupy", used] => do return .occupy (← parseNatArg used)
  | ["restore", used] => do return .restore (← parseNatArg used)
  | ["complete", provided] => do return .complete (← parseNatArg provided)
  | ["lose", used, provided] => do return .lose (← parseNatArg used) (← parseNatArg provided)
  | _ => none

def showHistory (h : History) : String := s!"{showAccount h.start}|{showList showEvent h.events}"

def parseHistory (s : String) : Option History :=
  match s.splitOn "|" with
  | [start, events] => do
    return ⟨← parseAccount (start.splitOn " "), ← parseList parseEvent events⟩
  | _ => none

def showOutcome (out : Outcome) : String := s!"{out.applied} {showAccount out.account}"

def parseOutcome (s : String) : Option Outcome :=
  match s.splitOn " " with
  | applied :: account => do return ⟨← parseNatArg applied, ← parseAccount account⟩
  | _ => none

def showOrder (o : Order) : String :=
  s!"{o.count} {showResources o.target} {showResources o.source}"

def parseOrder (s : String) : Option Order :=
  match s.splitOn " " with
  | count :: rest => do
    let count ← parseNatArg count
    let target ← parseResources (rest.take 2)
    let source ← parseResources (rest.drop 2)
    if h : source.minerals ≤ count * target.minerals ∧ source.vespene ≤ count * target.vespene then
      some ⟨count, target, source, h⟩
    else none
  | _ => none

def showWork : Work → String
  | .unstarted => "unstarted"
  | .production => "production"
  | .morph => "morph"
  | .construction => "construction"

def parseWork (s : String) : Option Work :=
  if s == "unstarted" then some .unstarted
  else if s == "production" then some .production
  else if s == "morph" then some .morph
  else if s == "construction" then some .construction
  else none

def showEnding : Ending → String
  | .cancelled => "cancelled"
  | .destroyed => "destroyed"

def parseEnding (s : String) : Option Ending :=
  if s == "cancelled" then some .cancelled
  else if s == "destroyed" then some .destroyed
  else none

def showAbandoned (x : Abandoned) : String :=
  s!"{showWork x.work} {showEnding x.ending} {showResources x.paid}"

def parseAbandoned (s : String) : Option Abandoned :=
  match s.splitOn " " with
  | work :: ending :: paid => do
    return ⟨← parseWork work, ← parseEnding ending, ← parseResources paid⟩
  | _ => none

def showPurchase (p : Purchase) : String := s!"{showResources p.funds} {showResources p.price}"

def parsePurchase (s : String) : Option Purchase := do
  let fields := s.splitOn " "
  return ⟨← parseResources (fields.take 2), ← parseResources (fields.drop 2)⟩

def showAnswer (answer : Bool) : String := if answer then "1" else "0"

def parseAnswer (s : String) : Option Bool :=
  if s == "1" then some true else if s == "0" then some false else none

def showQuestion (q : SupplyQuestion) : String := s!"{showSupply q.supply} {q.need}"

def parseQuestion (s : String) : Option SupplyQuestion := do
  let fields := s.splitOn " "
  match fields.drop 2 with
  | [need] => return ⟨← parseSupply (fields.take 2), ← parseNatArg need⟩
  | _ => none

def showVerdict : SupplyVerdict → String
  | .fits => "fits"
  | .blocked => "blocked"
  | .overLimit => "over-limit"

def parseVerdict (s : String) : Option SupplyVerdict :=
  if s == "fits" then some .fits
  else if s == "blocked" then some .blocked
  else if s == "over-limit" then some .overLimit
  else none

def runCodec : Codec History Outcome := ⟨showHistory, parseHistory, parseOutcome⟩

def orderCostCodec : Codec Order Resources :=
  ⟨showOrder, parseOrder, fun s => parseResources (s.splitOn " ")⟩

def refundCodec : Codec Abandoned Resources :=
  ⟨showAbandoned, parseAbandoned, fun s => parseResources (s.splitOn " ")⟩

def affordableCodec : Codec Purchase Bool := ⟨showPurchase, parsePurchase, parseAnswer⟩

def supplyVerdictCodec : Codec SupplyQuestion SupplyVerdict := ⟨showQuestion, parseQuestion, parseVerdict⟩

end ResourceLedger.Wire
