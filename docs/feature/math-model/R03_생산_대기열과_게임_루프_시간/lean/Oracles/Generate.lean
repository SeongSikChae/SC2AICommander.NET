import Conformance.Oracle
import ProductionTiming.Finish
import ProductionTiming.Progress
import ProductionTiming.Schedule

namespace ProductionTiming.Generate

open Conformance (nextSeed)

/-- The low bits of the seed sequence repeat quickly, so choices are drawn from the high ones. -/
def pick (seed bound : Nat) : Nat := seed / 2 ^ 32 % bound

/-- Whole loops, whole loops of boosted work, and amounts just around them come up often, because
that is where rounding shows. -/
def genTotal (seed maxLoops : Nat) : Nat :=
  let s1 := nextSeed seed
  let loops := pick s1 maxLoops + 1
  max 1 <| match pick seed 7 with
  | 0 => loops * 256
  | 1 => loops * 256 + 1
  | 2 => loops * 384
  | 3 => loops * 384 + 1
  | 4 => loops * 256 - 1
  | _ => loops * 256 + pick (nextSeed s1) 256

theorem genTotal_pos (seed maxLoops : Nat) : 0 < genTotal seed maxLoops := Nat.le_max_left _ _

/-- `count` spans in loop order that do not overlap, covering only loops later than `loop`. -/
def genSpans : (count seed loop : Nat) → List Span
  | 0, _, _ => []
  | count + 1, seed, loop =>
    let s1 := nextSeed seed
    let s2 := nextSeed s1
    let s3 := nextSeed s2
    let after := loop + [0, 0, 1, 2, 5, 9].getD (pick s1 6) 0
    let last := after + 1 + pick s2 12
    ⟨after, last, if pick s3 5 < 3 then .boosted else .halted⟩ :: genSpans count (nextSeed s3) last

/-- Most items are short, so that the spans cover much of them; a few last as long as real ones. -/
def genItem (seed size : Nat) : Item :=
  let s1 := nextSeed seed
  let s2 := nextSeed s1
  let s3 := nextSeed s2
  let s4 := nextSeed (nextSeed (nextSeed s3))
  let s5 := nextSeed s4
  let loop := pick s1 40
  let left := genTotal s3 (if pick (nextSeed s5) 8 = 0 then 3000 else 40)
  let done := if pick s4 2 = 0 then 0 else pick s5 (30 * 256) + 1
  ⟨genSpans (pick s2 (min size 4 + 1)) (nextSeed s5) (loop - min loop 6), loop, done, done + left,
    Nat.lt_add_of_pos_right (genTotal_pos _ _)⟩

/-- Loops around the ends of the item come up often. -/
def genMoment (seed size : Nat) : Moment :=
  let item := genItem (nextSeed seed) size
  let s1 := nextSeed (nextSeed (seed + 1))
  let finish := finishLoop item
  let loop := match pick seed 8 with
    | 0 => item.loop
    | 1 => finish - 1
    | 2 => finish
    | 3 => finish + 1 + pick s1 5
    | 4 => item.loop - min item.loop (pick s1 8)
    | _ => item.loop + pick s1 (finish - item.loop)
  if h : item.loop ≤ loop ∨ item.done = 0 then ⟨item, loop, h⟩ else ⟨item, item.loop, .inl (Nat.le_refl _)⟩

/-- The loops at which something about the placed orders changes. -/
def events (placed : List Placed) : List Nat :=
  placed.flatMap fun p => match p.2 with
    | .rejected => []
    | .withdrawn => [p.1.cancelled.getD 0]
    | .aborted start => [start, p.1.cancelled.getD 0]
    | .finished start finish => [start, finish]

/-- A loop not before `loop`: near an event after it, or one of a few from `loop` on when there is none. -/
def nearEvent (seed loop : Nat) (placed : List Placed) : Nat :=
  let s1 := nextSeed seed
  let later := (events placed).filter (loop < ·)
  if later.isEmpty then loop + pick seed 4
  else max loop (later.getD (pick seed later.length) loop + pick s1 3 - 1)

def genOrder (seed loop : Nat) (reactor : Bool) (spans : List Span) (earlier : List Placed) : Order :=
  let s1 := nextSeed seed
  let s2 := nextSeed s1
  let s3 := nextSeed (nextSeed s2)
  let s4 := nextSeed (nextSeed s3)
  let s5 := nextSeed s4
  let s6 := nextSeed s5
  let issued := if pick seed 5 < 3 then loop else nearEvent s1 loop earlier
  let total := genTotal s3 12
  let positive := genTotal_pos s3 12
  let free : Order := ⟨issued, 0, total, none, positive⟩
  let unheld := startLoop reactor earlier free
  let earliest := match pick s4 6 with
    | 0 => unheld + 1 + pick s5 10
    | 1 => unheld
    | 2 => issued
    | _ => 0
  let start := startLoop reactor earlier { free with earliest }
  let finish := finishLoop (free.startedAt spans start)
  let cancelled := match pick s5 12 with
    | 0 => some start
    | 1 => some (start + 1)
    | 2 => some (finish - 1)
    | 3 => some finish
    | 4 => some (issued + 1 + pick s6 (finish - issued))
    | _ => none
  ⟨issued, earliest, total, cancelled.filter (issued < ·), positive⟩

/-- Each order is drawn for the queue left by the orders before it. -/
def genOrders : (count seed loop : Nat) → Bool → List Span → List Placed → List Order
  | 0, _, _, _, _, _ => []
  | count + 1, seed, loop, reactor, spans, earlier =>
    let o := genOrder seed loop reactor spans earlier
    o :: genOrders count (nextSeed (nextSeed (nextSeed seed))) o.issued reactor spans
      (earlier ++ [(o, outcome reactor spans earlier o)])

def genQueue (seed size : Nat) : Queue :=
  let s1 := nextSeed seed
  let s2 := nextSeed s1
  let s3 := nextSeed s2
  let s4 := nextSeed (nextSeed s3)
  let reactor := pick seed 5 < 2
  let loop := pick s1 20
  let spans := genSpans (pick s2 (min size 4 + 1)) s4 loop
  ⟨reactor, spans, genOrders (pick s3 (size + 1)) (nextSeed s2 + 7) loop reactor spans []⟩

/-- One to three buildings with at most `size` orders each. -/
def genQueues (seed size : Nat) : List Queue :=
  let s1 := nextSeed seed
  let s2 := nextSeed (s1 + 11)
  let s3 := nextSeed (s2 + 13)
  [genQueue s1 size, genQueue s2 size, genQueue s3 size].take ([1, 1, 2, 3].getD (pick seed 4) 1)

end ProductionTiming.Generate
