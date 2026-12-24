import ProductionTiming.Finish

namespace ProductionTiming

/-- `earliest` is 0 unless missing supply keeps the item from starting when its turn in the queue comes.
Then it is the loop at which the item starts, or the loop of its cancellation if it never does. -/
structure Order where
  issued : Nat
  earliest : Nat
  total : Nat
  cancelled : Option Nat
  positive : 0 < total

/-- One building and the orders given to it, in the order they were given. -/
structure Queue where
  reactor : Bool
  spans : List Span
  orders : List Order

inductive Outcome where
  | rejected
  | withdrawn
  | aborted (start : Nat)
  | finished (start finish : Nat)

/-- How many items the building works on at once. -/
def slots (reactor : Bool) : Nat := if reactor then 2 else 1

/-- How many items fit in the queue, those being worked on included. -/
def capacity (reactor : Bool) : Nat := if reactor then 8 else 5

abbrev Placed := Order × Outcome

/-- Whether the order takes up room when another order is given at `loop`. A cancelled one still does
at the loop of the cancellation. -/
def Placed.inQueue (p : Placed) (loop : Nat) : Bool :=
  match p.2 with
  | .rejected => false
  | .withdrawn => p.1.cancelled.any (loop ≤ ·)
  | .aborted _ => p.1.cancelled.any (loop ≤ ·)
  | .finished _ finish => loop < finish

/-- Whether the order keeps its slot from an item that would start at `start`. The next item starts one
loop before the finish. -/
def Placed.holdsSlot (p : Placed) (start : Nat) : Bool :=
  match p.2 with
  | .rejected => false
  | .withdrawn => false
  | .aborted _ => p.1.cancelled.any (start < ·)
  | .finished _ finish => start + 1 < finish

/-- Until this loop the order is ahead of the ones after it. -/
def Placed.aheadUntil (p : Placed) : Nat :=
  match p.2 with
  | .rejected => 0
  | .withdrawn => p.1.cancelled.getD 0
  | .aborted start => start
  | .finished start _ => start

def Accepted (reactor : Bool) (earlier : List Placed) (o : Order) : Prop :=
  earlier.countP (·.inQueue o.issued) < capacity reactor

instance (reactor : Bool) (earlier : List Placed) (o : Order) : Decidable (Accepted reactor earlier o) := by
  unfold Accepted; infer_instance

def CanStart (reactor : Bool) (earlier : List Placed) (o : Order) (loop : Nat) : Prop :=
  o.issued ≤ loop ∧ o.earliest ≤ loop ∧ (∀ p ∈ earlier, p.aheadUntil ≤ loop) ∧
  earlier.countP (·.holdsSlot loop) < slots reactor

instance (reactor : Bool) (earlier : List Placed) (o : Order) (loop : Nat) :
    Decidable (CanStart reactor earlier o loop) := by unfold CanStart; infer_instance

def IsStart (reactor : Bool) (earlier : List Placed) (o : Order) (start : Nat) : Prop :=
  CanStart reactor earlier o start ∧ ∀ loop < start, ¬ CanStart reactor earlier o loop

instance (reactor : Bool) (earlier : List Placed) (o : Order) (start : Nat) :
    Decidable (IsStart reactor earlier o start) := by unfold IsStart; infer_instance

def Order.startedAt (o : Order) (spans : List Span) (start : Nat) : Item :=
  ⟨spans, start, 0, o.total, o.positive⟩

/-- Whether `out` is what becomes of `o`, given what became of the orders before it. -/
def IsOutcome (reactor : Bool) (spans : List Span) (earlier : List Placed) (o : Order) : Outcome → Prop
  | .rejected => ¬ Accepted reactor earlier o
  | .withdrawn => Accepted reactor earlier o ∧
      ∃ x ∈ o.cancelled, ∀ loop < x, ¬ CanStart reactor earlier o loop
  | .aborted start => Accepted reactor earlier o ∧ IsStart reactor earlier o start ∧
      ∃ x ∈ o.cancelled, start < x ∧ workAfter spans start (x - start) < o.total
  | .finished start finish => Accepted reactor earlier o ∧ IsStart reactor earlier o start ∧
      IsFinish (o.startedAt spans start) finish ∧ ∀ x ∈ o.cancelled, finish ≤ x

instance (reactor : Bool) (spans : List Span) (earlier : List Placed) (o : Order) :
    (out : Outcome) → Decidable (IsOutcome reactor spans earlier o out)
  | .rejected => by unfold IsOutcome; infer_instance
  | .withdrawn => by unfold IsOutcome; infer_instance
  | .aborted _ => by unfold IsOutcome; infer_instance
  | .finished _ _ => by unfold IsOutcome; infer_instance

def AreOutcomes (reactor : Bool) (spans : List Span) : List Placed → List Order → List Outcome → Prop
  | _, [], [] => True
  | _, [], _ :: _ => False
  | _, _ :: _, [] => False
  | earlier, o :: orders, out :: outs =>
    IsOutcome reactor spans earlier o out ∧ AreOutcomes reactor spans (earlier ++ [(o, out)]) orders outs

def decideAreOutcomes (reactor : Bool) (spans : List Span) :
    (earlier : List Placed) → (orders : List Order) → (outs : List Outcome) →
    Decidable (AreOutcomes reactor spans earlier orders outs)
  | _, [], [] => isTrue trivial
  | _, [], _ :: _ => isFalse id
  | _, _ :: _, [] => isFalse id
  | earlier, o :: orders, out :: outs =>
    have := decideAreOutcomes reactor spans (earlier ++ [(o, out)]) orders outs
    inferInstanceAs (Decidable (IsOutcome reactor spans earlier o out ∧
      AreOutcomes reactor spans (earlier ++ [(o, out)]) orders outs))

/-- Every building has its own queue, so each list of outcomes is judged by its own building. -/
def IsSchedule : List Queue → List (List Outcome) → Prop
  | [], [] => True
  | [], _ :: _ => False
  | _ :: _, [] => False
  | q :: queues, outs :: rest => AreOutcomes q.reactor q.spans [] q.orders outs ∧ IsSchedule queues rest

def decideIsSchedule : (queues : List Queue) → (outs : List (List Outcome)) → Decidable (IsSchedule queues outs)
  | [], [] => isTrue trivial
  | [], _ :: _ => isFalse id
  | _ :: _, [] => isFalse id
  | q :: queues, outs :: rest =>
    have := decideAreOutcomes q.reactor q.spans [] q.orders outs
    have := decideIsSchedule queues rest
    inferInstanceAs (Decidable (AreOutcomes q.reactor q.spans [] q.orders outs ∧ IsSchedule queues rest))

instance (queues : List Queue) (outs : List (List Outcome)) : Decidable (IsSchedule queues outs) :=
  decideIsSchedule queues outs

def firstFrom (p : Nat → Bool) : (fuel loop : Nat) → Nat
  | 0, loop => loop
  | fuel + 1, loop => if p loop then loop else firstFrom p fuel (loop + 1)

/-- From this loop on the order keeps no slot and lets the later ones start. -/
def Placed.settledBy (p : Placed) : Nat :=
  match p.2 with
  | .rejected => 0
  | .withdrawn => p.1.cancelled.getD 0
  | .aborted start => start + p.1.cancelled.getD 0
  | .finished start finish => start + finish

def allSettledBy (earlier : List Placed) : Nat := earlier.foldr (fun p rest => max p.settledBy rest) 0

def startLoop (reactor : Bool) (earlier : List Placed) (o : Order) : Nat :=
  firstFrom (fun loop => CanStart reactor earlier o loop) (o.earliest + allSettledBy earlier) o.issued

def outcome (reactor : Bool) (spans : List Span) (earlier : List Placed) (o : Order) : Outcome :=
  if Accepted reactor earlier o then
    let start := startLoop reactor earlier o
    let finish := finishLoop (o.startedAt spans start)
    match o.cancelled with
    | none => .finished start finish
    | some x => if x ≤ start then .withdrawn else if x < finish then .aborted start else .finished start finish
  else .rejected

def outcomes (reactor : Bool) (spans : List Span) : List Placed → List Order → List Outcome
  | _, [] => []
  | earlier, o :: orders =>
    let out := outcome reactor spans earlier o
    out :: outcomes reactor spans (earlier ++ [(o, out)]) orders

def schedule (queues : List Queue) : List (List Outcome) :=
  queues.map fun q => outcomes q.reactor q.spans [] q.orders

theorem firstFrom_spec (p : Nat → Bool) (fuel loop : Nat) (h : p (loop + fuel) = true) :
    p (firstFrom p fuel loop) = true ∧ ∀ l, loop ≤ l → l < firstFrom p fuel loop → p l = false := by
  induction fuel generalizing loop with
  | zero => exact ⟨h, fun l atLeast before => by simp only [firstFrom] at before; omega⟩
  | succ fuel ih =>
    unfold firstFrom
    split
    · rename_i now; exact ⟨now, fun l atLeast before => by omega⟩
    · rename_i notNow
      obtain ⟨holds, noneBefore⟩ := ih (loop + 1) (by rwa [Nat.add_assoc, Nat.add_comm 1])
      refine ⟨holds, fun l atLeast before => ?_⟩
      by_cases first : l = loop
      · subst first; simpa using notNow
      · exact noneBefore l (by omega) before

theorem settledBy_le (earlier : List Placed) : ∀ p ∈ earlier, p.settledBy ≤ allSettledBy earlier := by
  induction earlier with
  | nil => simp
  | cons head rest ih =>
    intro p member
    simp only [allSettledBy, List.foldr_cons]
    rcases List.mem_cons.mp member with rfl | member
    · exact Nat.le_max_left _ _
    · exact Nat.le_trans (ih p member) (Nat.le_max_right _ _)

theorem aheadUntil_le_settledBy (p : Placed) : p.aheadUntil ≤ p.settledBy := by
  obtain ⟨o, out⟩ := p
  cases out <;> simp [Placed.aheadUntil, Placed.settledBy]

theorem holdsSlot_settled (p : Placed) (loop : Nat) (h : p.settledBy ≤ loop) : p.holdsSlot loop = false := by
  obtain ⟨o, out⟩ := p
  cases out <;> simp only [Placed.settledBy, Placed.holdsSlot] at h ⊢ <;>
    cases cancel : o.cancelled <;> simp [cancel] at h ⊢ <;> omega

theorem isStart_startLoop (reactor : Bool) (earlier : List Placed) (o : Order) :
    IsStart reactor earlier o (startLoop reactor earlier o) := by
  have possible : CanStart reactor earlier o (o.issued + (o.earliest + allSettledBy earlier)) := by
    refine ⟨by omega, by omega, fun p member => ?_, ?_⟩
    · have := settledBy_le earlier p member
      have := aheadUntil_le_settledBy p
      omega
    · rw [List.countP_eq_zero.mpr]
      · unfold slots; split <;> omega
      · intro p member
        have := settledBy_le earlier p member
        exact Bool.not_eq_true _ ▸ holdsSlot_settled p _ (by omega)
  obtain ⟨holds, noneBefore⟩ := firstFrom_spec (fun loop => decide (CanStart reactor earlier o loop)) _ o.issued
    (by simpa using possible)
  refine ⟨of_decide_eq_true holds, fun loop before can => ?_⟩
  exact of_decide_eq_false (noneBefore loop can.1 before) can

theorem isOutcome_outcome (reactor : Bool) (spans : List Span) (earlier : List Placed) (o : Order) :
    IsOutcome reactor spans earlier o (outcome reactor spans earlier o) := by
  have start := isStart_startLoop reactor earlier o
  have finish := isFinish_finishLoop (o.startedAt spans (startLoop reactor earlier o))
  unfold outcome
  split
  · rename_i accepted
    cases cancel : o.cancelled with
    | none => exact ⟨accepted, start, finish, by simp [cancel]⟩
    | some x =>
      simp only
      split
      · exact ⟨accepted, x, by simp [cancel], fun loop before => start.2 loop (by omega)⟩
      · split
        · rename_i started unfinished
          refine ⟨accepted, start, x, by simp [cancel], by omega, ?_⟩
          have before := finish.2.1
          simp only [Order.startedAt, Nat.zero_add] at before unfinished ⊢
          exact Nat.lt_of_le_of_lt (workAfter_mono _ _ (by omega)) before
        · rename_i started late
          exact ⟨accepted, start, finish, by simp [cancel]; omega⟩
  · rename_i full; exact full

theorem areOutcomes_outcomes (reactor : Bool) (spans : List Span) (earlier : List Placed) (orders : List Order) :
    AreOutcomes reactor spans earlier orders (outcomes reactor spans earlier orders) := by
  induction orders generalizing earlier with
  | nil => trivial
  | cons o orders ih => exact ⟨isOutcome_outcome reactor spans earlier o, ih _⟩

theorem isSchedule_schedule (queues : List Queue) : IsSchedule queues (schedule queues) := by
  induction queues with
  | nil => trivial
  | cons q queues ih => exact ⟨areOutcomes_outcomes q.reactor q.spans [] q.orders, ih⟩

end ProductionTiming

open ProductionTiming in
theorem «R03-R3» : ∀ queues : List Queue, IsSchedule queues (schedule queues) := isSchedule_schedule
