namespace ProductionTiming

/-- Amounts of work are counted in 1/256 of what one game loop does at normal speed. -/
def normalSpeed : Nat := 256

inductive Pace where
  | boosted
  | halted

def Pace.speed : Pace → Nat
  | .boosted => 384
  | .halted => 0

/-- The loops later than `after`, up to and including `last`, run at `pace`. -/
structure Span where
  after : Nat
  last : Nat
  pace : Pace

def Span.Covers (s : Span) (loop : Nat) : Prop := s.after < loop ∧ loop ≤ s.last

instance (s : Span) (loop : Nat) : Decidable (s.Covers loop) := by
  unfold Span.Covers; infer_instance

def speedAt (spans : List Span) (loop : Nat) : Nat :=
  match spans.find? (·.Covers loop) with
  | some s => s.pace.speed
  | none => normalSpeed

/-- The work done in the `count` loops that follow `loop`. -/
def workAfter (spans : List Span) (loop : Nat) : (count : Nat) → Nat
  | 0 => 0
  | count + 1 => workAfter spans loop count + speedAt spans (loop + count + 1)

/-- An item in progress: at `loop`, `done` of `total` is finished. -/
structure Item where
  spans : List Span
  loop : Nat
  done : Nat
  total : Nat
  unfinished : done < total

theorem workAfter_succ (spans : List Span) (loop count : Nat) :
    workAfter spans loop (count + 1) = speedAt spans (loop + 1) + workAfter spans (loop + 1) count := by
  induction count with
  | zero => simp [workAfter]
  | succ count ih =>
    rw [workAfter, ih, workAfter, show loop + (count + 1) + 1 = loop + 1 + count + 1 by omega]
    omega

/-- `done` plus the work of the `count` loops that follow `loop`, without using more stack for more
loops. -/
def addWork (spans : List Span) : (count loop done : Nat) → Nat
  | 0, _, done => done
  | count + 1, loop, done => addWork spans count (loop + 1) (done + speedAt spans (loop + 1))

theorem addWork_eq (spans : List Span) (count loop done : Nat) :
    addWork spans count loop done = done + workAfter spans loop count := by
  induction count generalizing loop done with
  | zero => simp [addWork, workAfter]
  | succ count ih => rw [addWork, ih, workAfter_succ, Nat.add_assoc]

def workAfterFast (spans : List Span) (loop count : Nat) : Nat := addWork spans count loop 0

@[csimp] theorem workAfter_eq_workAfterFast : @workAfter = @workAfterFast := by
  funext spans loop count
  rw [workAfterFast, addWork_eq, Nat.zero_add]

theorem workAfter_mono (spans : List Span) (loop : Nat) {m n : Nat} (h : m ≤ n) :
    workAfter spans loop m ≤ workAfter spans loop n := by
  induction n with
  | zero => rw [Nat.le_zero.mp h]; exact Nat.le_refl _
  | succ n ih =>
    by_cases same : m = n + 1
    · rw [same]; exact Nat.le_refl _
    · exact Nat.le_trans (ih (by omega)) (Nat.le_add_right _ _)

end ProductionTiming
