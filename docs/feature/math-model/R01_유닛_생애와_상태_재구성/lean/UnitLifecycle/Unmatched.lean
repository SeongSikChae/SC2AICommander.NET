import UnitLifecycle.StateAt

namespace UnitLifecycle

/-- The events of `rest` that do not fit, judged one by one by the life of their tag so far;
`before` holds the events that came earlier. -/
def misfits (before : List Event) : List Event → List Event
  | [] => []
  | e :: rest =>
    if fits (life before e.tag) e.change then misfits (before ++ [e]) rest
    else e :: misfits (before ++ [e]) rest

def IsUnmatched (q : Query) (out : List Event) : Prop := out = misfits [] q.reached

instance (q : Query) (out : List Event) : Decidable (IsUnmatched q out) := by
  unfold IsUnmatched; infer_instance

def collectUnmatched (units : List LiveUnit) : List Event → List Event
  | [] => []
  | e :: rest =>
    if fits (find units e.tag) e.change then collectUnmatched (advance units e) rest
    else e :: collectUnmatched units rest

def unmatched (q : Query) : List Event := collectUnmatched [] q.reached

theorem life_append (before : List Event) (e : Event) (t : Nat) :
    life (before ++ [e]) t = if e.tag = t then step t (life before t) e.change else life before t := by
  by_cases h : e.tag = t <;> simp [life, List.filter_append, h]

theorem collectUnmatched_eq (events before : List Event) (units : List LiveUnit)
    (h : ∀ t, find units t = life before t) :
    collectUnmatched units events = misfits before events := by
  induction events generalizing before units with
  | nil => rfl
  | cons e rest ih =>
    unfold collectUnmatched misfits
    rw [h e.tag]
    split
    · exact ih _ _ fun t => by rw [find_advance, life_append, h t]
    · rename_i hf
      rw [ih (before ++ [e]) units]
      intro t
      rw [life_append, h t]
      split
      · rename_i ht
        subst ht
        simp [step, hf]
      · rfl

end UnitLifecycle

open UnitLifecycle in
theorem «R01-R3» : ∀ q : Query, IsUnmatched q (unmatched q) := by
  intro q
  exact collectUnmatched_eq _ _ _ fun _ => rfl
