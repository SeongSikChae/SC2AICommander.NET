import ResourceLedger.Basic

namespace ResourceLedger

structure History where
  start : Account
  events : List Event

/-- `applied` is how many events come before the first impossible one, or all of them. -/
structure Outcome where
  applied : Nat
  account : Account

def total (part : Account → Nat) (side : Event → Account) (events : List Event) : Nat :=
  (events.map fun e => part (side e)).sum

/-- One amount of the account is what it was at the start, plus all gains, minus all losses. -/
def Balances (part : Account → Nat) (start : Account) (events : List Event) (a : Account) : Prop :=
  part a + total part loss events = part start + total part gain events

instance (part : Account → Nat) (start : Account) (events : List Event) (a : Account) :
    Decidable (Balances part start events a) := by unfold Balances; infer_instance

def Balanced (start : Account) (events : List Event) (a : Account) : Prop :=
  Balances (·.funds.minerals) start events a ∧
  Balances (·.funds.vespene) start events a ∧
  Balances (·.supply.used) start events a ∧
  Balances (·.supply.provided) start events a

instance (start : Account) (events : List Event) (a : Account) : Decidable (Balanced start events a) := by
  unfold Balanced; infer_instance

def AllPossible (a : Account) : List Event → Prop
  | [] => True
  | e :: rest => Possible a e ∧ AllPossible (apply a e) rest

def decideAllPossible : (a : Account) → (events : List Event) → Decidable (AllPossible a events)
  | _, [] => isTrue trivial
  | a, e :: rest =>
    have := decideAllPossible (apply a e) rest
    inferInstanceAs (Decidable (Possible a e ∧ AllPossible (apply a e) rest))

instance (a : Account) (events : List Event) : Decidable (AllPossible a events) :=
  decideAllPossible a events

def StopsAt (a : Account) : List Event → Prop
  | [] => True
  | e :: _ => ¬ Possible a e

instance (a : Account) (events : List Event) : Decidable (StopsAt a events) := by
  cases events <;> unfold StopsAt <;> infer_instance

def IsOutcome (h : History) (out : Outcome) : Prop :=
  out.applied ≤ h.events.length ∧
  AllPossible h.start (h.events.take out.applied) ∧
  Balanced h.start (h.events.take out.applied) out.account ∧
  StopsAt out.account (h.events.drop out.applied)

instance (h : History) (out : Outcome) : Decidable (IsOutcome h out) := by
  unfold IsOutcome; infer_instance

def runFrom (a : Account) : List Event → Outcome
  | [] => ⟨0, a⟩
  | e :: rest =>
    if Possible a e then
      let out := runFrom (apply a e) rest
      ⟨out.applied + 1, out.account⟩
    else ⟨0, a⟩

def run (h : History) : Outcome := runFrom h.start h.events

theorem balanced_cons (a : Account) (e : Event) (rest : List Event) (b : Account)
    (possible : Possible a e) (balanced : Balanced (apply a e) rest b) :
    Balanced a (e :: rest) b := by
  cases e <;>
    simp_all [Balanced, Balances, total, apply, gain, loss, zero, Possible, Pays] <;> omega

theorem isOutcome_runFrom (events : List Event) (a : Account) :
    IsOutcome ⟨a, events⟩ (runFrom a events) := by
  induction events generalizing a with
  | nil => simp [IsOutcome, runFrom, AllPossible, Balanced, Balances, StopsAt, total]
  | cons e rest ih =>
    unfold runFrom
    split
    · rename_i possible
      obtain ⟨le, all, balanced, stops⟩ := ih (apply a e)
      refine ⟨by simpa using le, ?_, ?_, ?_⟩
      · simpa [AllPossible] using ⟨possible, all⟩
      · simpa using balanced_cons a e _ _ possible balanced
      · simpa using stops
    · rename_i impossible
      exact ⟨Nat.zero_le _, trivial, by simp [Balanced, Balances, total], impossible⟩

end ResourceLedger

open ResourceLedger in
theorem «R02-R1» : ∀ h : History, IsOutcome h (run h) :=
  fun h => isOutcome_runFrom h.events h.start
