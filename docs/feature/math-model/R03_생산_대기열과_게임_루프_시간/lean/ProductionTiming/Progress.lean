import ProductionTiming.Basic

namespace ProductionTiming

/-- Asks how far `item` is at `loop`. What was done before `item.loop` is only known when it
is nothing. -/
structure Moment where
  item : Item
  loop : Nat
  known : item.loop ≤ loop ∨ item.done = 0

structure Progress where
  done : Nat
  total : Nat

def IsProgress (m : Moment) (p : Progress) : Prop :=
  p.done = min m.item.total (m.item.done + workAfter m.item.spans m.item.loop (m.loop - m.item.loop)) ∧
  p.total = m.item.total

instance (m : Moment) (p : Progress) : Decidable (IsProgress m p) := by
  unfold IsProgress; infer_instance

def stepProgress (spans : List Span) (total : Nat) : (count loop done : Nat) → Nat
  | 0, _, done => done
  | count + 1, loop, done =>
    stepProgress spans total count (loop + 1) (min total (done + speedAt spans (loop + 1)))

def progress (m : Moment) : Progress :=
  ⟨stepProgress m.item.spans m.item.total (m.loop - m.item.loop) m.item.loop m.item.done, m.item.total⟩

theorem stepProgress_eq (spans : List Span) (total count loop done : Nat) (h : done ≤ total) :
    stepProgress spans total count loop done = min total (done + workAfter spans loop count) := by
  induction count generalizing loop done with
  | zero => simp only [stepProgress, workAfter]; omega
  | succ count ih =>
    rw [stepProgress, ih _ _ (Nat.min_le_left _ _), workAfter_succ]
    omega

theorem isProgress_progress (m : Moment) : IsProgress m (progress m) :=
  ⟨stepProgress_eq _ _ _ _ _ (Nat.le_of_lt m.item.unfinished), rfl⟩

end ProductionTiming

open ProductionTiming in
theorem «R03-R2» : ∀ m : Moment, IsProgress m (progress m) := isProgress_progress
