import SelectionTracking.Tracking

namespace SelectionTracking

/-- One entry of a replay in file order. A command comes with the tags of the player's units that
were alive in its loop, even if they died in it. -/
inductive Entry where
  | change (event : Event)
  | command (alive : List Nat)

/-- For each command of `entries` in order, the units of `alive` in the selection that the changes up
to that command leave. `before` holds the changes that came earlier. -/
def receivedBy (before : List Event) : List Entry → List (List Nat)
  | [] => []
  | .change event :: rest => receivedBy (before ++ [event]) rest
  | .command alive :: rest =>
    (boardAfter before).selection.filter (alive.contains ·) :: receivedBy before rest

def IsRecipients (entries : List Entry) (out : List (List Nat)) : Prop :=
  out = receivedBy [] entries

instance (entries : List Entry) (out : List (List Nat)) : Decidable (IsRecipients entries out) := by
  unfold IsRecipients; infer_instance

def collectRecipients (board : Board) : List Entry → List (List Nat)
  | [] => []
  | .change event :: rest => collectRecipients (apply board event) rest
  | .command alive :: rest =>
    board.selection.filter (alive.contains ·) :: collectRecipients board rest

def recipients (entries : List Entry) : List (List Nat) := collectRecipients Board.empty entries

theorem collectRecipients_eq (entries : List Entry) (before : List Event) :
    collectRecipients (boardAfter before) entries = receivedBy before entries := by
  induction entries generalizing before with
  | nil => rfl
  | cons entry rest ih =>
    cases entry with
    | change event => rw [collectRecipients, receivedBy, apply_boardAfter, ih]
    | command alive => rw [collectRecipients, receivedBy, ih]

end SelectionTracking

open SelectionTracking in
theorem «R06-R2» : ∀ entries : List Entry, IsRecipients entries (recipients entries) :=
  fun entries => collectRecipients_eq entries []
