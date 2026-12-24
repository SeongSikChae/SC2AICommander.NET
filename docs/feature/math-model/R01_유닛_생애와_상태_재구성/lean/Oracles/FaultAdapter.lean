import Oracles.Wire
import Oracles.Run

open UnitLifecycle

namespace UnitLifecycle.Fault

def sameIndex (a b : Nat) : Bool := a / 2 ^ 18 == b / 2 ^ 18

def findByIndex (units : List LiveUnit) (tag : Nat) : Option LiveUnit :=
  units.find? fun u => sameIndex u.tag tag

def advanceByIndex (units : List LiveUnit) (e : Event) : List LiveUnit :=
  let others := units.filter fun u => !sameIndex u.tag e.tag
  match step e.tag (findByIndex units e.tag) e.change with
  | some u => put u others
  | none => others

def reverseSameLoop (events : List Event) : List Event :=
  (events.splitBy fun a b => a.loop == b.loop).flatMap List.reverse

def advanceBornOverwrites (units : List LiveUnit) (e : Event) : List LiveUnit :=
  match e.change with
  | .born t o => put ⟨e.tag, t, o, true⟩ units
  | _ => advance units e

def advanceInitOverwrites (units : List LiveUnit) (e : Event) : List LiveUnit :=
  match e.change with
  | .init t o => put ⟨e.tag, t, o, false⟩ units
  | _ => advance units e

/-- `dead` holds the tags whose unit a death has removed. -/
def advanceNoRebirth : List LiveUnit × List Nat → Event → List LiveUnit × List Nat
  | (units, dead), e =>
    match e.change with
    | .born _ _ | .init _ _ => if e.tag ∈ dead then (units, dead) else (advance units e, dead)
    | .died => (advance units e, if (find units e.tag).isSome then e.tag :: dead else dead)
    | _ => (advance units e, dead)

def advanceTypeChangeCreates (units : List LiveUnit) (e : Event) : List LiveUnit :=
  match e.change, find units e.tag with
  | .typeChange t, none => put ⟨e.tag, t, 0, true⟩ units
  | _, _ => advance units e

def isTypeChange : Change → Bool
  | .typeChange _ => true
  | _ => false

def isOwnerChange : Change → Bool
  | .ownerChange _ => true
  | _ => false

def stateAtFault : String → Option (Query → List LiveUnit)
  | "none" => some stateAt
  | "skip-loop-t" => some fun q => (q.events.filter (·.loop < q.loop)).foldl advance []
  | "all-loops" => some fun q => q.events.foldl advance []
  | "reverse-same-loop" => some fun q => (reverseSameLoop q.reached).foldl advance []
  | "index-only" => some fun q => q.reached.foldl advanceByIndex []
  | "born-overwrites" => some fun q => q.reached.foldl advanceBornOverwrites []
  | "init-overwrites" => some fun q => q.reached.foldl advanceInitOverwrites []
  | "no-rebirth" => some fun q => (q.reached.foldl advanceNoRebirth ([], [])).1
  | "type-change-creates" => some fun q => q.reached.foldl advanceTypeChangeCreates []
  | "ignore-type-change" => some fun q =>
    (q.reached.filter fun e => !isTypeChange e.change).foldl advance []
  | "ignore-owner-change" => some fun q =>
    (q.reached.filter fun e => !isOwnerChange e.change).foldl advance []
  | "drop-incomplete" => some fun q => (stateAt q).filter (·.complete)
  | "incomplete-as-complete" => some fun q => (stateAt q).map fun u => { u with complete := true }
  | _ => none

def mapUnits (s : State) (f : LiveUnit → LiveUnit) (keepsTag : ∀ u, (f u).tag = u.tag) : State :=
  ⟨s.units.map f, by simpa [Function.comp_def, keepsTag] using s.ascending⟩

def absentOpposites (s : State) (out : List Tally) : List Tally :=
  out.filterMap fun r =>
    let opposite : Tally := { r with complete := !r.complete, count := 0 }
    if opposite.kind ∈ s.units.map (·.kind) then none else some opposite

def tallyFault : String → Option (State → List Tally)
  | "none" => some tally
  | "drop-incomplete" => some fun s => (tally s).filter (·.complete)
  | "merge-complete" => some fun s =>
    tally (mapUnits s (fun u => { u with complete := true }) fun _ => rfl)
  | "ignore-owner" => some fun s => tally (mapUnits s (fun u => { u with owner := 0 }) fun _ => rfl)
  | "repeat-kind" => some fun s => (tally s).take 1 ++ tally s
  | "absent-kind" => some fun s => tally s ++ absentOpposites s (tally s)
  | _ => none

/-- Like the model's collector, with the lookup, the transition and the choice of reported events
given by the caller. -/
def collect (lookUp : List LiveUnit → Nat → Option LiveUnit)
    (next : List LiveUnit → Event → List LiveUnit) (reports : Option LiveUnit → Change → Bool)
    (units : List LiveUnit) : List Event → List Event
  | [] => []
  | e :: rest =>
    let later := collect lookUp next reports (next units e) rest
    if reports (lookUp units e.tag) e.change then e :: later else later

def misfit (u : Option LiveUnit) (c : Change) : Bool := !fits u c

def misfitButDoneOnComplete : Option LiveUnit → Change → Bool
  | some ⟨_, _, _, true⟩, .done => false
  | u, c => misfit u c

def misfitButBornOnLive : Option LiveUnit → Change → Bool
  | some _, .born _ _ => false
  | u, c => misfit u c

def misfitButInitOnLive : Option LiveUnit → Change → Bool
  | some _, .init _ _ => false
  | u, c => misfit u c

def misfitOrTypeChangeOfBuilding : Option LiveUnit → Change → Bool
  | some ⟨_, _, _, false⟩, .typeChange _ => true
  | u, c => misfit u c

def unmatchedReporting (reports : Option LiveUnit → Change → Bool) (q : Query) : List Event :=
  collect find advance reports [] q.reached

def unmatchedFault : String → Option (Query → List Event)
  | "none" => some unmatched
  | "report-nothing" => some fun _ => []
  | "all-loops" => some fun q => collectUnmatched [] q.events
  | "reverse-order" => some fun q => (unmatched q).reverse
  | "once-per-event" => some fun q => (unmatched q).eraseDups
  | "skip-done-on-complete" => some (unmatchedReporting misfitButDoneOnComplete)
  | "skip-born-on-live" => some (unmatchedReporting misfitButBornOnLive)
  | "skip-init-on-live" => some (unmatchedReporting misfitButInitOnLive)
  | "report-type-change-of-building" => some (unmatchedReporting misfitOrTypeChangeOfBuilding)
  | "index-only" => some fun q => collect findByIndex advanceByIndex misfit [] q.reached
  | _ => none

def diffByIndex (m : Moments) : Diff where
  created := tagsWhere m.after fun u => !m.before.units.any fun v => sameIndex v.tag u.tag
  died := tagsWhere m.before fun u => !m.after.units.any fun v => sameIndex v.tag u.tag
  completed := tagsWhere m.after fun u =>
    u.complete && !m.before.units.any fun v => sameIndex v.tag u.tag && v.complete

def isBefore (m : Moments) (tag : Nat) : Bool := m.before.units.any (·.tag == tag)

def diffFault : String → Option (Moments → Diff)
  | "none" => some diff
  | "index-only" => some diffByIndex
  | "completed-only-from-building" => some fun m =>
    { diff m with completed := (diff m).completed.filter (isBefore m) }
  | "completed-only-new" => some fun m =>
    { diff m with completed := (diff m).completed.filter fun t => !isBefore m t }
  | "completed-again" => some fun m => { diff m with completed := tagsWhere m.after (·.complete) }
  | "created-skips-incomplete" => some fun m =>
    { diff m with created := tagsWhere m.after fun u => u.complete && !isBefore m u.tag }
  | "died-skips-incomplete" => some fun m =>
    { diff m with
      died := tagsWhere m.before fun u => u.complete && !m.after.units.any (·.tag == u.tag) }
  | "type-change-as-death" => some fun m =>
    { diff m with
      died := tagsWhere m.before fun u =>
        !m.after.units.any fun v => v.tag == u.tag && v.type == u.type }
  | "owner-change-as-creation" => some fun m =>
    { diff m with
      created := tagsWhere m.after fun u =>
        !m.before.units.any fun v => v.tag == u.tag && v.owner == u.owner }
  | _ => none

def run {I O : Type} (codec : Conformance.Codec I O) (calculation : Option (I → O))
    (showOutput : O → String) (fault inFile outFile : String) : IO UInt32 := do
  match calculation with
  | some model => runModel codec model showOutput inFile outFile
  | none =>
    IO.eprintln s!"unknown fault: {fault}"
    return 2

end UnitLifecycle.Fault

open UnitLifecycle.Fault in
/-- Runs the model with one deliberate fault (`none`: without one), to see that the oracle reports it:
`<requirement> <fault> <input file> <output file>`. -/
def main : List String → IO UInt32
  | ["R01-R1", f, i, o] =>
    run Wire.stateAtCodec (stateAtFault f) (Wire.showList Wire.showUnit) f i o
  | ["R01-R2", f, i, o] => run Wire.tallyCodec (tallyFault f) (Wire.showList Wire.showTally) f i o
  | ["R01-R3", f, i, o] =>
    run Wire.unmatchedCodec (unmatchedFault f) (Wire.showList Wire.showEvent) f i o
  | ["R01-R4", f, i, o] => run Wire.diffCodec (diffFault f) Wire.showDiff f i o
  | _ => do
    IO.eprintln "usage: <requirement> <fault> <input-file> <output-file>"
    return 2
