import WorkerAssignment.Assignment
import WorkerAssignment.Transfer
import Conformance.Oracle

namespace WorkerAssignment.Wire

open Conformance (Codec parseNatArg)

def showList {α : Type} (item : α → String) (items : List α) : String :=
  if items.isEmpty then "-" else ";".intercalate (items.map item)

def parseList {α : Type} (item : String → Option α) (s : String) : Option (List α) :=
  if s == "-" then some [] else (s.splitOn ";").mapM item

def showResource : Resource → String
  | .mineral => "mineral"
  | .gas => "gas"

def parseResource (s : String) : Option Resource :=
  if s == "mineral" then some .mineral else if s == "gas" then some .gas else none

def showSite (s : Site) : String := s!"{s.base} {showResource s.resource} {s.workers} {s.seats}"

def parseSite (s : String) : Option Site :=
  match s.splitOn " " with
  | [base, resource, workers, seats] => do
    return ⟨← parseNatArg base, ← parseResource resource, ← parseNatArg workers, ← parseNatArg seats⟩
  | _ => none

def showEconomy (e : Economy) : String := s!"{showList showSite e.sites}|{e.idle}"

def parseEconomy (s : String) : Option Economy :=
  match s.splitOn "|" with
  | [sites, idle] => do return ⟨← parseList parseSite sites, ← parseNatArg idle⟩
  | _ => none

def showAssignment (a : Assignment) : String := s!"{showList toString a.counts}|{a.idle}"

def parseAssignment (s : String) : Option Assignment :=
  match s.splitOn "|" with
  | [counts, idle] => do return ⟨← parseList parseNatArg counts, ← parseNatArg idle⟩
  | _ => none

def showChange (c : Change) : String := s!"{c.base} {c.before} {c.after}"

def parseChange (s : String) : Option Change :=
  match s.splitOn " " with
  | [base, before, after] => do return ⟨← parseNatArg base, ← parseNatArg before, ← parseNatArg after⟩
  | _ => none

def showRebalance (r : Rebalance) : String := showList showChange r.sites

def parseRebalance (s : String) : Option Rebalance := do
  let sites ← parseList parseChange s
  if covered : workersBefore sites ≤ workersAfter sites then some ⟨sites, covered⟩ else none

def showTransfer (t : Transfer) : String := s!"{(t.source.map toString).getD "idle"} {t.target} {t.count}"

def parseSource (s : String) : Option (Option Nat) := if s == "idle" then some none else (parseNatArg s).map some

def parseTransfer (s : String) : Option Transfer :=
  match s.splitOn " " with
  | [source, target, count] => do return ⟨← parseSource source, ← parseNatArg target, ← parseNatArg count⟩
  | _ => none

def assignmentCodec : Codec Economy Assignment := ⟨showEconomy, parseEconomy, parseAssignment⟩

def transferCodec : Codec Rebalance (List Transfer) := ⟨showRebalance, parseRebalance, parseList parseTransfer⟩

end WorkerAssignment.Wire
