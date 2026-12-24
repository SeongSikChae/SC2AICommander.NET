import Conformance.Oracle
import ResourceLedger.Run
import ResourceLedger.OrderCost
import ResourceLedger.Refund
import ResourceLedger.Affordable
import ResourceLedger.SupplyVerdict

namespace ResourceLedger.Generate

open Conformance (nextSeed)

/-- The low bits of the seed sequence repeat quickly, so choices are drawn from the high ones. -/
def pick (seed bound : Nat) : Nat := seed / 2 ^ 32 % bound

/-- `limit` itself, one or two more, or anything up to `limit`, so that both sides of a limit come up
often. -/
def around (choice amount limit : Nat) : Nat :=
  match pick choice 6 with
  | 0 => limit
  | 1 => limit + 1
  | 2 => limit + 2
  | 3 => limit - 1
  | _ => pick amount (limit + 1)

def genPrice (seed : Nat) : Resources :=
  ⟨[0, 25, 50, 75, 100, 125, 150, 175, 200, 250, 300, 350, 400, 37].getD (pick seed 14) 50,
   [0, 0, 25, 50, 75, 100, 125, 150, 175, 200, 250, 13].getD (pick (nextSeed seed) 12) 0⟩

def genFunds (seed : Nat) : Resources := ⟨pick seed 500, pick (nextSeed seed) 400⟩

/-- Below, at and above the limit of 400 halves. -/
def genProvided (seed : Nat) : Nat :=
  [0, 8, 24, 26, 42, 200, 376, 392, 400, 408, 440, 1198].getD (pick seed 12) 26

def genSupply (seed : Nat) : Supply :=
  let provided := genProvided seed
  let s1 := nextSeed seed
  let s2 := nextSeed s1
  ⟨around s1 s2 (min provided supplyLimit), provided⟩

def genNeed (seed : Nat) : Nat := [0, 0, 1, 2, 4, 6, 8, 12, 16].getD (pick seed 9) 2

/-- Most spending stays within the funds, while using them up exactly and going one gas over them
both come up often. -/
def genSpend (seed : Nat) (funds : Resources) : Resources :=
  let s1 := nextSeed seed
  let s2 := nextSeed s1
  match pick seed 6 with
  | 0 => funds
  | 1 => genPrice s1
  | 2 => ⟨funds.minerals, funds.vespene + 1⟩
  | _ => ⟨pick s1 (funds.minerals + 1), pick s2 (funds.vespene + 1)⟩

def genLose (seed : Nat) (supply : Supply) : Event :=
  let s1 := nextSeed seed
  let s2 := nextSeed s1
  match pick seed 8 with
  | 0 => .lose supply.used supply.provided
  | 1 => .lose (supply.used + 1) 0
  | 2 => .lose 0 (supply.provided + 1)
  | 3 => .lose 0 (min supply.provided 16)
  | 4 => .lose 0 (min supply.provided 16)
  | _ => .lose (pick s1 (min supply.used 12 + 1)) (pick s2 (min supply.provided 16 + 1))

/-- Occupying takes exactly the free supply now and then; the rest of the needs are common ones. -/
def genOccupy (seed : Nat) (supply : Supply) : Event :=
  match pick seed 4 with
  | 0 => .occupy (supply.usable - supply.used)
  | _ => .occupy (genNeed (nextSeed seed))

def genEvent (seed : Nat) (a : Account) : Event :=
  let s1 := nextSeed seed
  match pick seed 12 with
  | 0 => .income (genPrice s1)
  | 1 => .income (genPrice s1)
  | 2 => .refund (genPrice s1)
  | 3 => .spend (genSpend s1 a.funds)
  | 4 => .spend (genSpend s1 a.funds)
  | 5 => .occupy 0
  | 6 => genOccupy s1 a.supply
  | 7 => genOccupy s1 a.supply
  | 8 => .restore (genNeed s1)
  | 9 => .complete ([8, 16, 26].getD (pick s1 3) 16)
  | _ => genLose s1 a.supply

/-- Each event is drawn for the account left by the events before it. -/
def genEvents : Nat → Nat → Account → List Event
  | 0, _, _ => []
  | count + 1, seed, a =>
    let e := genEvent (nextSeed seed) a
    e :: genEvents count (nextSeed (nextSeed seed)) (apply a e)

/-- At most `size` events. -/
def genHistory (seed size : Nat) : History :=
  let s1 := nextSeed seed
  let s2 := nextSeed s1
  let s3 := nextSeed (nextSeed s2)
  let start : Account := ⟨genFunds s1, genSupply s2⟩
  ⟨start, genEvents (pick seed (size + 1)) s3 start⟩

/-- Cuts the source down to what the targets are worth, as `Order` demands. -/
def cappedOrder (count : Nat) (target source : Resources) : Order :=
  ⟨count, target,
    ⟨min source.minerals (count * target.minerals), min source.vespene (count * target.vespene)⟩,
    Nat.min_le_right _ _, Nat.min_le_right _ _⟩

def genOrder (seed _size : Nat) : Order :=
  let count := [1, 1, 1, 2, 2, 3].getD (pick seed 6) 1
  let s1 := nextSeed seed
  let s2 := nextSeed (nextSeed s1)
  let s3 := nextSeed (nextSeed s2)
  cappedOrder count (genPrice s1) (if pick s3 3 = 0 then ⟨0, 0⟩ else genPrice s2)

def genWork (seed : Nat) : Work :=
  match pick seed 4 with
  | 0 => .unstarted
  | 1 => .production
  | 2 => .morph
  | _ => .construction

def genEnding (seed : Nat) : Ending :=
  match pick seed 2 with
  | 0 => .cancelled
  | _ => .destroyed

def genAbandoned (seed _size : Nat) : Abandoned :=
  let s1 := nextSeed seed
  let s2 := nextSeed s1
  let s3 := nextSeed s2
  let paid : Resources := if pick s2 2 = 0 then genPrice s3 else ⟨pick s3 600, pick (nextSeed s3) 600⟩
  ⟨genWork seed, genEnding s1, paid⟩

/-- Each amount held is drawn around the price, on its own. -/
def genPurchase (seed _size : Nat) : Purchase :=
  let price := genPrice seed
  let s1 := nextSeed (nextSeed seed)
  let s2 := nextSeed s1
  let s3 := nextSeed s2
  let s4 := nextSeed s3
  ⟨⟨around s1 s2 price.minerals, around s3 s4 price.vespene⟩, price⟩

/-- Three times in four the use after the need is met, otherwise the use before it, is drawn around
the usable supply or the limit. -/
def genQuestion (seed _size : Nat) : SupplyQuestion :=
  let provided := genProvided seed
  let s1 := nextSeed seed
  let s2 := nextSeed s1
  let s3 := nextSeed s2
  let s4 := nextSeed s3
  let need := genNeed s1
  let edge := if pick s2 3 = 0 then supplyLimit else min provided supplyLimit
  ⟨⟨around s3 s4 edge - (if pick s4 4 = 0 then 0 else need), provided⟩, need⟩

end ResourceLedger.Generate
