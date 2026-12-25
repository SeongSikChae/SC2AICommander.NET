import SelectionTracking.Tracking

namespace SelectionTracking

def Removal.exceeds (removal : Removal) (tags : List Nat) : Bool :=
  removal.positions.any (tags.length ≤ ·)

/-- Whether the removal of an event names a position that its list does not have. -/
def outside (board : Board) : Event → Bool
  | .select removal _ => removal.exceeds board.selection
  | .set _ => false
  | .append group removal => removal.exceeds board.groups[group]
  | .recall group removal => removal.exceeds board.groups[group]
  | .clear _ => false
  | .setAndSteal _ => false
  | .appendAndSteal group removal => removal.exceeds board.groups[group]

/-- The places in the whole list, counted from 0, of the events of `rest` that are outside the board
left by all events before them. `before` holds the events that came earlier. -/
def outsideAfter (before : List Event) : List Event → List Nat
  | [] => []
  | event :: rest =>
    if outside (boardAfter before) event then before.length :: outsideAfter (before ++ [event]) rest
    else outsideAfter (before ++ [event]) rest

def IsOutOfRange (events : List Event) (out : List Nat) : Prop := out = outsideAfter [] events

instance (events : List Event) (out : List Nat) : Decidable (IsOutOfRange events out) := by
  unfold IsOutOfRange; infer_instance

def collectOutOfRange (board : Board) (place : Nat) : List Event → List Nat
  | [] => []
  | event :: rest =>
    let later := collectOutOfRange (apply board event) (place + 1) rest
    if outside board event then place :: later else later

def outOfRange (events : List Event) : List Nat := collectOutOfRange Board.empty 0 events

theorem collectOutOfRange_eq (events before : List Event) :
    collectOutOfRange (boardAfter before) before.length events = outsideAfter before events := by
  induction events generalizing before with
  | nil => rfl
  | cons event rest ih =>
    have := ih (before ++ [event])
    rw [List.length_append, List.length_singleton] at this
    simp only [collectOutOfRange, outsideAfter, apply_boardAfter, this]

end SelectionTracking

open SelectionTracking in
theorem «R06-R4» : ∀ events : List Event, IsOutOfRange events (outOfRange events) :=
  fun events => collectOutOfRange_eq events []
