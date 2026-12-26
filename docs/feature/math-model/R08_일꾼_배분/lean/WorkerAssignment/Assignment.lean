import WorkerAssignment.Basic

namespace WorkerAssignment

inductive Resource where
  | mineral
  | gas
  deriving Inhabited

instance (a b : Resource) : Decidable (a = b) := by
  cases a <;> cases b <;> first | exact isTrue rfl | exact isFalse nofun

/-- The minerals of one base, or one gas structure. -/
structure Site where
  base : Nat
  resource : Resource
  workers : Nat
  seats : Nat
  deriving Inhabited

structure Economy where
  sites : List Site
  idle : Nat

structure Assignment where
  counts : List Nat
  idle : Nat
  deriving DecidableEq

def Economy.size (e : Economy) : Nat := e.sites.length
def Economy.site (e : Economy) (k : Nat) : Site := e.sites.getD k default
def Economy.workers (e : Economy) (k : Nat) : Nat := (e.site k).workers
def Assignment.count (a : Assignment) (k : Nat) : Nat := a.counts.getD k 0

/-- Nobody is lost or counted twice, no site gets more than both its seats and the workers it has, and
the idle workers do not grow. -/
def Fits (e : Economy) (a : Assignment) : Prop :=
  a.counts.length = e.size ∧
  sumTo e.size a.count + a.idle = sumTo e.size e.workers + e.idle ∧
  a.idle ≤ e.idle ∧
  ∀ k < e.size, a.count k ≤ max (e.site k).workers (e.site k).seats

def emptySeats (e : Economy) (x : Nat → Nat) : Nat := sumTo e.size fun k => (e.site k).seats - x k

def emptyGasSeats (e : Economy) (x : Nat → Nat) : Nat :=
  sumTo e.size fun k => if (e.site k).resource = .gas then (e.site k).seats - x k else 0

def inBase (e : Economy) (base : Nat) (x : Nat → Nat) : Nat :=
  sumTo e.size fun k => if (e.site k).base = base then x k else 0

def FirstOfBase (e : Economy) (k : Nat) : Prop := ∀ m < k, (e.site m).base ≠ (e.site k).base

instance (e : Economy) (k : Nat) : Decidable (FirstOfBase e k) := by unfold FirstOfBase; infer_instance

/-- How many workers the bases lose, over all bases. Each base is counted at its first site. -/
def leavingBase (e : Economy) (x : Nat → Nat) : Nat :=
  sumTo e.size fun k =>
    if FirstOfBase e k then inBase e (e.site k).base e.workers - inBase e (e.site k).base x else 0

def leavingSite (e : Economy) (x : Nat → Nat) : Nat := sumTo e.size fun k => e.workers k - x k

/-- At the first site where the two differ, `x` has more workers. -/
def Ahead (n : Nat) (x y : Nat → Nat) : Prop := ∃ k, k < n ∧ y k < x k ∧ ∀ m < k, x m = y m

instance (n : Nat) (x y : Nat → Nat) : Decidable (Ahead n x y) :=
  decidable_of_iff ((List.range n).any (fun k => decide (y k < x k ∧ ∀ m < k, x m = y m)) = true) (by
    simp [Ahead])

/-- The aims in their order; the next one counts only when the ones before it are equal. -/
def Better (e : Economy) (x y : Nat → Nat) : Prop :=
  emptySeats e x < emptySeats e y ∨ emptySeats e x = emptySeats e y ∧
  (emptyGasSeats e x < emptyGasSeats e y ∨ emptyGasSeats e x = emptyGasSeats e y ∧
  (leavingBase e x < leavingBase e y ∨ leavingBase e x = leavingBase e y ∧
  (leavingSite e x < leavingSite e y ∨ leavingSite e x = leavingSite e y ∧
  Ahead e.size x y)))

instance (e : Economy) (x y : Nat → Nat) : Decidable (Better e x y) := by unfold Better; infer_instance

/-- `a` fits, and it is better than every other assignment that fits. -/
def IsBest (e : Economy) (a : Assignment) : Prop :=
  Fits e a ∧ ∀ b, Fits e b → b = a ∨ Better e a.count b.count

/-! The model puts one worker elsewhere as long as that is better. A slot is a site, or the idle workers
as the last one. -/

def Assignment.slot (a : Assignment) (n k : Nat) : Nat := if k < n then a.count k else a.idle

def ofSlots (n : Nat) (x : Nat → Nat) : Assignment := ⟨(List.range n).map x, x n⟩

def Economy.room (e : Economy) (k : Nat) : Nat :=
  if k < e.size then max (e.site k).workers (e.site k).seats else e.idle

def exchanges (e : Economy) (a : Assignment) : List Assignment :=
  let slots := List.range (e.size + 1)
  slots.flatMap fun i => (slots.filter fun j => i ≠ j ∧ 0 < a.slot e.size i ∧ a.slot e.size j < e.room j).map
    fun j => ofSlots e.size (moved (a.slot e.size) i j)

theorem count_ofSlots {n k : Nat} (x : Nat → Nat) (h : k < n) : (ofSlots n x).count k = x k := by
  simp [ofSlots, Assignment.count, List.getD, h]

theorem slot_ofSlots {n k : Nat} (x : Nat → Nat) (h : k ≤ n) : (ofSlots n x).slot n k = x k := by
  unfold Assignment.slot
  split
  · exact count_ofSlots x (by omega)
  · rw [show k = n by omega]; rfl

theorem mem_exchanges {e : Economy} {a b : Assignment} (h : b ∈ exchanges e a) :
    ∃ i j, i ≤ e.size ∧ j ≤ e.size ∧ i ≠ j ∧ 0 < a.slot e.size i ∧ a.slot e.size j < e.room j ∧
      b = ofSlots e.size (moved (a.slot e.size) i j) := by
  simp only [exchanges, List.mem_flatMap, List.mem_map, List.mem_filter, List.mem_range, decide_eq_true_eq] at h
  obtain ⟨i, hi, j, ⟨hj, apart, some, room⟩, same⟩ := h
  exact ⟨i, j, by omega, by omega, apart, some, room, same.symm⟩

theorem mem_exchanges_of {e : Economy} {a : Assignment} {i j : Nat} (hi : i ≤ e.size) (hj : j ≤ e.size)
    (apart : i ≠ j) (some : 0 < a.slot e.size i) (room : a.slot e.size j < e.room j) :
    ofSlots e.size (moved (a.slot e.size) i j) ∈ exchanges e a := by
  simp only [exchanges, List.mem_flatMap, List.mem_map, List.mem_filter, List.mem_range, decide_eq_true_eq]
  exact ⟨i, by omega, j, ⟨by omega, apart, some, room⟩, rfl⟩

/-- The aims look at the sites only. -/
theorem better_congr {e : Economy} {x x' y y' : Nat → Nat} (hx : ∀ k < e.size, x k = x' k)
    (hy : ∀ k < e.size, y k = y' k) : Better e x y ↔ Better e x' y' := by
  have aims : ∀ {z z' : Nat → Nat}, (∀ k < e.size, z k = z' k) →
      emptySeats e z = emptySeats e z' ∧ emptyGasSeats e z = emptyGasSeats e z' ∧
        leavingBase e z = leavingBase e z' ∧ leavingSite e z = leavingSite e z' := by
    intro z z' h
    refine ⟨sumTo_congr fun k hk => by rw [h k hk], sumTo_congr fun k hk => by rw [h k hk],
      sumTo_congr fun k _ => ?_, sumTo_congr fun k hk => by rw [h k hk]⟩
    rw [show inBase e (e.site k).base z = inBase e (e.site k).base z' from
      sumTo_congr fun m hm => by rw [h m hm]]
  have ahead : Ahead e.size x y ↔ Ahead e.size x' y' := by
    constructor
    · rintro ⟨k, hk, lt, same⟩
      exact ⟨k, hk, by rw [← hx k hk, ← hy k hk]; exact lt, fun m hm => by
        rw [← hx m (by omega), ← hy m (by omega)]; exact same m hm⟩
    · rintro ⟨k, hk, lt, same⟩
      exact ⟨k, hk, by rw [hx k hk, hy k hk]; exact lt, fun m hm => by
        rw [hx m (by omega), hy m (by omega)]; exact same m hm⟩
  obtain ⟨x1, x2, x3, x4⟩ := aims hx
  obtain ⟨y1, y2, y3, y4⟩ := aims hy
  unfold Better
  rw [x1, x2, x3, x4, y1, y2, y3, y4, ahead]

theorem ahead_moved {n i j : Nat} {x : Nat → Nat} (hi : i ≤ n) (hj : j ≤ n) (apart : i ≠ j) (some : 0 < x i) :
    Ahead n (moved x i j) x ↔ j < i := by
  constructor
  · rintro ⟨k, _, lt, same⟩
    simp only [moved] at lt same
    by_cases ki : k = i
    · simp [ki] at lt; omega
    · by_cases kj : k = j
      · refine Nat.lt_of_not_le fun le => ?_
        have := same i (by omega)
        simp at this; omega
      · simp [ki, kj] at lt
  · intro lt
    exact ⟨j, by omega, by simp [moved, apart.symm], fun m hm => by
      simp [moved, show m ≠ i by omega, show m ≠ j by omega]⟩

def slotOrder (e : Economy) (a : Assignment) : Nat := sumTo (e.size + 1) fun k => k * a.slot e.size k

theorem slotOrder_lt {e : Economy} {a b : Assignment} (h : b ∈ exchanges e a)
    (ahead : Ahead e.size b.count a.count) : slotOrder e b < slotOrder e a := by
  obtain ⟨i, j, hi, hj, apart, some, _, rfl⟩ := mem_exchanges h
  have back : Ahead e.size (moved (a.slot e.size) i j) (a.slot e.size) := by
    obtain ⟨k, hk, lt, same⟩ := ahead
    have at_ : ∀ m < e.size, a.slot e.size m = a.count m := fun m hm => by simp [Assignment.slot, hm]
    refine ⟨k, hk, ?_, fun m hm => ?_⟩
    · rw [at_ k hk, ← count_ofSlots (moved (a.slot e.size) i j) hk]; exact lt
    · rw [at_ m (by omega), ← count_ofSlots (moved (a.slot e.size) i j) (show m < e.size by omega)]
      exact same m hm
  have lower := (ahead_moved hi hj apart some).mp back
  have shift := sumTo_moved (n := e.size + 1) (fun k => k) (show i < _ by omega) (show j < _ by omega) apart some
  have same : slotOrder e (ofSlots e.size (moved (a.slot e.size) i j)) =
      sumTo (e.size + 1) fun k => k * moved (a.slot e.size) i j k :=
    sumTo_congr fun k hk => by rw [slot_ofSlots _ (by omega)]
  rw [same]; unfold slotOrder; omega

def settle (e : Economy) (a : Assignment) : Assignment :=
  match _found : (exchanges e a).find? fun b => Better e b.count a.count with
  | none => a
  | some b => settle e b
termination_by (emptySeats e a.count, emptyGasSeats e a.count, leavingBase e a.count, leavingSite e a.count,
  slotOrder e a)
decreasing_by
  have better : Better e b.count a.count := by simpa using List.find?_some _found
  have order := slotOrder_lt (List.mem_of_find?_eq_some _found)
  simp only [Prod.lex_def]
  unfold Better at better
  rcases better with h | ⟨h1, h | ⟨h2, h | ⟨h3, h | ⟨h4, h⟩⟩⟩⟩
  · exact .inl h
  · exact .inr ⟨h1, .inl h⟩
  · exact .inr ⟨h1, .inr ⟨h2, .inl h⟩⟩
  · exact .inr ⟨h1, .inr ⟨h2, .inr ⟨h3, .inl h⟩⟩⟩
  · exact .inr ⟨h1, .inr ⟨h2, .inr ⟨h3, .inr ⟨h4, order h⟩⟩⟩⟩

def assign (e : Economy) : Assignment := settle e ⟨e.sites.map (·.workers), e.idle⟩

/-! An assignment that no single exchange improves is the best one. Take any other assignment: one of its
workers can be put where the first has more, which makes it no worse and brings it closer. -/

def baseWeight (e : Economy) (base k : Nat) : Nat := if k < e.size ∧ (e.site k).base = base then 1 else 0

/-- The sites of the same base weigh one. The idle workers are a group of their own. -/
def groupWeight (e : Economy) (i k : Nat) : Nat :=
  if i < e.size then baseWeight e (e.site i).base k else if k = i then 1 else 0

theorem inBase_eq (e : Economy) (base : Nat) (x : Nat → Nat) :
    inBase e base x = sumTo (e.size + 1) fun k => baseWeight e base k * x k := by
  simp only [sumTo, baseWeight, Nat.lt_irrefl, false_and, ite_false, Nat.zero_mul, Nat.add_zero]
  exact sumTo_congr fun k hk => by by_cases h : (e.site k).base = base <;> simp [hk, h]

theorem groupWeight_le (e : Economy) (i k : Nat) : groupWeight e i k ≤ 1 := by
  unfold groupWeight baseWeight; repeat' split
  all_goals omega

theorem groupWeight_self (e : Economy) (i : Nat) : groupWeight e i i = 1 := by
  unfold groupWeight baseWeight; split <;> simp [*]

theorem baseWeight_eq_of_group {e : Economy} {i k : Nat} (h : groupWeight e i k = 1)
    (base : Nat) : baseWeight e base i = baseWeight e base k := by
  unfold groupWeight at h
  split at h
  · rename_i hi
    unfold baseWeight at h ⊢
    split at h
    · rename_i both; simp [hi, both.1, both.2]
    · omega
  · split at h
    · rename_i same; rw [same]
    · omega

/-- A worker can go from `i` to `j` in `x` and from `j` to `i` in `u`. For every base either nothing
changes, or both move toward each other. -/
def Meets (e : Economy) (x u : Nat → Nat) (i j : Nat) : Prop :=
  i ≤ e.size ∧ j ≤ e.size ∧ u i < x i ∧ x j < u j ∧
  ∀ base, baseWeight e base i = baseWeight e base j ∨
    (baseWeight e base i = 1 ∧ baseWeight e base j = 0 ∧ inBase e base u < inBase e base x) ∨
    (baseWeight e base i = 0 ∧ baseWeight e base j = 1 ∧ inBase e base x < inBase e base u)

theorem exists_in_group {e : Economy} {x u : Nat → Nat} {j : Nat} (hj : j ≤ e.size) (lt : x j < u j)
    (sums : sumTo (e.size + 1) (fun k => groupWeight e j k * u k) ≤
      sumTo (e.size + 1) fun k => groupWeight e j k * x k) :
    ∃ i, i ≤ e.size ∧ u i < x i ∧ groupWeight e j i = 1 := by
  obtain ⟨i, hi, more⟩ := exists_lt_of_sumTo_le (i := j) sums (by omega) (by
    simpa [groupWeight_self] using lt)
  have := groupWeight_le e j i
  rcases (by omega : groupWeight e j i = 0 ∨ groupWeight e j i = 1) with zero | one
  · simp [zero] at more
  · exact ⟨i, by omega, by simpa [one] using more, one⟩

theorem inBase_of_weight {e : Economy} {base i : Nat} (h : baseWeight e base i = 1) (x : Nat → Nat) :
    inBase e base x = sumTo (e.size + 1) fun k => groupWeight e i k * x k := by
  unfold baseWeight at h
  split at h
  · rename_i both
    rw [inBase_eq]
    exact sumTo_congr fun k _ => by simp [groupWeight, both.1, both.2]
  · omega

theorem baseWeight_cases (e : Economy) (base k : Nat) : baseWeight e base k = 0 ∨ baseWeight e base k = 1 := by
  unfold baseWeight; split <;> simp

theorem exists_meets {e : Economy} {x u : Nat → Nat} (total : sumTo (e.size + 1) x = sumTo (e.size + 1) u)
    (differ : ∃ k, k ≤ e.size ∧ x k ≠ u k) : ∃ i j, Meets e x u i j := by
  have both : (∃ i, i ≤ e.size ∧ u i < x i) ∧ ∃ j, j ≤ e.size ∧ x j < u j := by
    obtain ⟨k, hk, ne⟩ := differ
    rcases Nat.lt_or_gt_of_ne ne with lt | gt
    · obtain ⟨i, hi, more⟩ := exists_lt_of_sumTo_le (Nat.le_of_eq total.symm) (i := k) (by omega) lt
      exact ⟨⟨i, by omega, more⟩, k, hk, lt⟩
    · obtain ⟨j, hj, more⟩ := exists_lt_of_sumTo_le (Nat.le_of_eq total) (i := k) (by omega) gt
      exact ⟨⟨k, hk, gt⟩, j, by omega, more⟩
  obtain ⟨⟨i, hi, more⟩, j, hj, less⟩ := both
  by_cases near : sumTo (e.size + 1) (fun k => groupWeight e j k * u k) ≤
      sumTo (e.size + 1) fun k => groupWeight e j k * x k
  · obtain ⟨m, hm, gt, group⟩ := exists_in_group hj less near
    exact ⟨m, j, hm, hj, gt, less, fun base => .inl (baseWeight_eq_of_group group base).symm⟩
  by_cases near' : sumTo (e.size + 1) (fun k => groupWeight e i k * x k) ≤
      sumTo (e.size + 1) fun k => groupWeight e i k * u k
  · obtain ⟨m, hm, gt, group⟩ := exists_in_group hi more near'
    exact ⟨i, m, hi, hm, more, gt, fun base => .inl (baseWeight_eq_of_group group base)⟩
  refine ⟨i, j, hi, hj, more, less, fun base => ?_⟩
  rcases baseWeight_cases e base i with i0 | i1 <;> rcases baseWeight_cases e base j with j0 | j1
  · exact .inl (by omega)
  · exact .inr (.inr ⟨i0, j1, by rw [inBase_of_weight j1, inBase_of_weight j1]; omega⟩)
  · exact .inr (.inl ⟨i1, j0, by rw [inBase_of_weight i1, inBase_of_weight i1]; omega⟩)
  · exact .inl (by omega)

theorem Meets.apart {e : Economy} {x u : Nat → Nat} {i j : Nat} (h : Meets e x u i j) : i ≠ j := by
  rintro rfl
  have := h.2.2.1; have := h.2.2.2.1; omega

theorem Meets.site_le {e : Economy} {x u : Nat → Nat} {i j : Nat} (h : Meets e x u i j) (goal k : Nat) :
    (goal - moved x i j k) + (goal - moved u j i k) ≤ (goal - x k) + (goal - u k) := by
  have apart := h.apart
  obtain ⟨_, _, more, less, _⟩ := h
  unfold moved
  by_cases ki : k = i
  · subst ki; simp only [ite_true, apart, ite_false]; omega
  · by_cases kj : k = j
    · subst kj; simp only [ite_true, ki, ite_false]; omega
    · simp [ki, kj]

theorem Meets.base_le {e : Economy} {x u : Nat → Nat} {i j : Nat} (h : Meets e x u i j) (goal base : Nat) :
    (goal - inBase e base (moved x i j)) + (goal - inBase e base (moved u j i)) ≤
      (goal - inBase e base x) + (goal - inBase e base u) := by
  have apart := h.apart
  obtain ⟨hi, hj, more, less, bases⟩ := h
  have out := sumTo_moved (n := e.size + 1) (x := x) (baseWeight e base) (show i < _ by omega)
    (show j < _ by omega) apart (by omega)
  have back := sumTo_moved (n := e.size + 1) (x := u) (baseWeight e base) (show j < _ by omega)
    (show i < _ by omega) apart.symm (by omega)
  simp only [← inBase_eq] at out back
  rcases bases base with same | ⟨i1, j0, lt⟩ | ⟨i0, j1, lt⟩ <;> omega

theorem Meets.aims_le {e : Economy} {x u : Nat → Nat} {i j : Nat} (h : Meets e x u i j) :
    emptySeats e (moved x i j) + emptySeats e (moved u j i) ≤ emptySeats e x + emptySeats e u ∧
    emptyGasSeats e (moved x i j) + emptyGasSeats e (moved u j i) ≤ emptyGasSeats e x + emptyGasSeats e u ∧
    leavingBase e (moved x i j) + leavingBase e (moved u j i) ≤ leavingBase e x + leavingBase e u ∧
    leavingSite e (moved x i j) + leavingSite e (moved u j i) ≤ leavingSite e x + leavingSite e u := by
  refine ⟨sumTo_pair_le fun k _ => h.site_le _ k, sumTo_pair_le fun k _ => ?_, sumTo_pair_le fun k _ => ?_,
    sumTo_pair_le fun k _ => h.site_le _ k⟩
  · by_cases gas : (e.site k).resource = .gas
    · simpa [gas] using h.site_le _ k
    · simp [gas]
  · by_cases first : FirstOfBase e k
    · simpa [first] using h.base_le _ _
    · simp [first]

/-- When the exchange does not improve `x`, the one the other way improves `u`. -/
theorem Meets.better_back {e : Economy} {x u : Nat → Nat} {i j : Nat} (h : Meets e x u i j)
    (stuck : ¬ Better e (moved x i j) x) : Better e (moved u j i) u := by
  obtain ⟨a1, a2, a3, a4⟩ := h.aims_le
  have apart := h.apart
  obtain ⟨hi, hj, more, less, _⟩ := h
  have ahead : Ahead e.size (moved x i j) x ∨ Ahead e.size (moved u j i) u := by
    rw [ahead_moved hi hj apart (by omega), ahead_moved hj hi apart.symm (by omega)]; omega
  unfold Better at stuck ⊢
  by_cases y : Ahead e.size (moved x i j) x
  · simp only [y, and_true] at stuck
    omega
  · have z := ahead.resolve_left y
    simp only [y, and_false, or_false] at stuck
    simp only [z, and_true]
    omega

theorem Ahead.trans {n : Nat} {x y z : Nat → Nat} (xy : Ahead n x y) (yz : Ahead n y z) : Ahead n x z := by
  obtain ⟨k, hk, lt, same⟩ := xy
  obtain ⟨m, hm, lt', same'⟩ := yz
  rcases Nat.lt_trichotomy k m with less | rfl | more
  · exact ⟨k, hk, by rw [← same' k less]; exact lt, fun l hl => (same l hl).trans (same' l (by omega))⟩
  · exact ⟨k, hk, by omega, fun l hl => (same l hl).trans (same' l hl)⟩
  · exact ⟨m, hm, by rw [same m more]; exact lt', fun l hl => (same l (by omega)).trans (same' l hl)⟩

theorem Better.trans {e : Economy} {x y z : Nat → Nat} (xy : Better e x y) (yz : Better e y z) :
    Better e x z := by
  unfold Better at *
  by_cases h : Ahead e.size x y ∧ Ahead e.size y z
  · have := h.1.trans h.2
    simp only [h.1, and_true] at xy
    simp only [h.2, and_true] at yz
    simp only [this, and_true]
    omega
  · by_cases p : Ahead e.size x y <;> by_cases q : Ahead e.size y z
    · exact absurd ⟨p, q⟩ h
    all_goals
      simp only [p, and_true, and_false, or_false] at xy
      simp only [q, and_true, and_false, or_false] at yz
      omega

theorem Better.irrefl {e : Economy} {x : Nat → Nat} : ¬ Better e x x := by
  unfold Better Ahead
  rintro (h | ⟨_, h | ⟨_, h | ⟨_, h | ⟨_, _, _, h, _⟩⟩⟩⟩) <;> omega

theorem sumTo_slot (e : Economy) (a : Assignment) :
    sumTo (e.size + 1) (a.slot e.size) = sumTo e.size a.count + a.idle := by
  simp only [sumTo, Assignment.slot, Nat.lt_irrefl, ite_false]
  rw [sumTo_congr (g := a.count) fun k hk => by simp [Assignment.slot, hk]]

theorem Fits.slot_le {e : Economy} {a : Assignment} (h : Fits e a) (k : Nat) :
    a.slot e.size k ≤ e.room k := by
  obtain ⟨_, _, idle, sites⟩ := h
  unfold Assignment.slot Economy.room
  split
  · exact sites k (by assumption)
  · exact idle

theorem Fits.ext {e : Economy} {a b : Assignment} (ha : Fits e a) (hb : Fits e b)
    (same : ∀ k ≤ e.size, a.slot e.size k = b.slot e.size k) : a = b := by
  obtain ⟨counts, idle⟩ := a
  obtain ⟨counts', idle'⟩ := b
  have hi : idle = idle' := by simpa [Assignment.slot] using same e.size (Nat.le_refl _)
  have la : counts.length = e.size := ha.1
  have lb : counts'.length = e.size := hb.1
  have hc : counts = counts' := by
    refine List.ext_getElem (by omega) fun k h1 h2 => ?_
    have := same k (by omega)
    simpa [Assignment.slot, Assignment.count, List.getD, show k < e.size by omega, h1, h2] using this
  rw [hi, hc]

theorem fits_moved {e : Economy} {a : Assignment} (h : Fits e a) {i j : Nat} (hi : i ≤ e.size)
    (hj : j ≤ e.size) (apart : i ≠ j) (some : 0 < a.slot e.size i) (room : a.slot e.size j < e.room j) :
    Fits e (ofSlots e.size (moved (a.slot e.size) i j)) := by
  have within : ∀ k, moved (a.slot e.size) i j k ≤ e.room k := fun k => by
    have := h.slot_le k
    unfold moved
    split
    · omega
    · split
      · rename_i kj; subst kj; omega
      · exact this
  have shift := sumTo_moved (n := e.size + 1) (fun _ => 1) (show i < _ by omega) (show j < _ by omega) apart some
  have shift : sumTo (e.size + 1) (moved (a.slot e.size) i j) + 1 = sumTo (e.size + 1) (a.slot e.size) + 1 := by
    simp only [Nat.one_mul] at shift
    exact shift
  refine ⟨by simp [ofSlots], ?_, ?_, fun k hk => ?_⟩
  · rw [← h.2.1, ← sumTo_slot, ← sumTo_slot]
    rw [sumTo_congr fun k hk => slot_ofSlots (moved (a.slot e.size) i j) (show k ≤ e.size by omega)]
    exact Nat.add_right_cancel shift
  · simpa [ofSlots, Economy.room] using within e.size
  · rw [count_ofSlots _ hk]
    simpa [Economy.room, hk] using within k

theorem fits_exchange {e : Economy} {a b : Assignment} (h : Fits e a) (member : b ∈ exchanges e a) :
    Fits e b := by
  obtain ⟨i, j, hi, hj, apart, some, room, rfl⟩ := mem_exchanges member
  exact fits_moved h hi hj apart some room

theorem slot_eq_count {e : Economy} (a : Assignment) : ∀ k < e.size, a.slot e.size k = a.count k :=
  fun k hk => by simp [Assignment.slot, hk]

theorem isBest_of_stuck {e : Economy} {a : Assignment} (fits : Fits e a)
    (stuck : ∀ b ∈ exchanges e a, ¬ Better e b.count a.count) : IsBest e a := by
  refine ⟨fits, fun b hb => ?_⟩
  generalize gap : sumTo (e.size + 1) (fun k => b.slot e.size k - a.slot e.size k) = distance
  induction distance using Nat.strongRecOn generalizing b with
  | _ distance ih =>
    by_cases same : ∀ k ≤ e.size, a.slot e.size k = b.slot e.size k
    · exact .inl (fits.ext hb same).symm
    have total : sumTo (e.size + 1) (a.slot e.size) = sumTo (e.size + 1) (b.slot e.size) := by
      rw [sumTo_slot, sumTo_slot, fits.2.1, hb.2.1]
    have differ : ∃ k, k ≤ e.size ∧ a.slot e.size k ≠ b.slot e.size k :=
      Classical.byContradiction fun none => same fun k hk =>
        Classical.byContradiction fun ne => none ⟨k, hk, ne⟩
    obtain ⟨i, j, meets⟩ := exists_meets total differ
    have apart := meets.apart
    have back := meets
    obtain ⟨hi, hj, more, less, _⟩ := meets
    have here := fits.slot_le i
    have there := hb.slot_le j
    have improved := back.better_back fun better => stuck _
      (mem_exchanges_of hi hj apart (by omega) (by omega))
      ((better_congr (fun k hk => (count_ofSlots _ hk).symm) (slot_eq_count a)).mp better)
    have closer := fits_moved hb hj hi apart.symm (by omega) (by omega)
    have step : Better e (ofSlots e.size (moved (b.slot e.size) j i)).count b.count :=
      (better_congr (fun k hk => (count_ofSlots _ hk).symm) (slot_eq_count b)).mp improved
    have near : sumTo (e.size + 1) (fun k =>
        (ofSlots e.size (moved (b.slot e.size) j i)).slot e.size k - a.slot e.size k) < distance := by
      rw [← gap]
      refine sumTo_lt (i := j) (fun k hk => ?_) (by omega) ?_
      · rw [slot_ofSlots _ (by omega)]
        unfold moved
        by_cases kj : k = j
        · simp only [kj, ite_true]; omega
        · by_cases ki : k = i
          · subst ki; simp only [kj, ite_true, ite_false]; omega
          · simp [kj, ki]
      · rw [slot_ofSlots _ hj]
        simp only [moved, ite_true]; omega
    rcases ih _ near _ closer rfl with rfl | better
    · exact .inr step
    · exact .inr (better.trans step)

theorem isBest_settle (e : Economy) (a : Assignment) (fits : Fits e a) : IsBest e (settle e a) := by
  fun_induction settle e a with
  | case1 a none =>
    exact isBest_of_stuck fits fun b member => by simpa using List.find?_eq_none.mp none b member
  | case2 a b found ih => exact ih (fits_exchange fits (List.mem_of_find?_eq_some found))

theorem isBest_assign (e : Economy) : IsBest e (assign e) := by
  have count : ∀ k < e.size, (Assignment.mk (e.sites.map (·.workers)) e.idle).count k = e.workers k :=
    fun k hk => by
      have : k < e.sites.length := hk
      simp [Assignment.count, Economy.workers, Economy.site, List.getD, this]
  refine isBest_settle e _ ⟨by simp [Economy.size], ?_, Nat.le_refl _, fun k hk => ?_⟩
  · rw [sumTo_congr count]
  · rw [count k hk]; exact Nat.le_max_left _ _

theorem IsBest.unique {e : Economy} {a b : Assignment} (ha : IsBest e a) (hb : IsBest e b) : a = b := by
  rcases ha.2 b hb.1 with same | ab
  · exact same.symm
  · rcases hb.2 a ha.1 with same | ba
    · exact same
    · exact absurd (ab.trans ba) Better.irrefl

instance (e : Economy) (a : Assignment) : Decidable (IsBest e a) :=
  decidable_of_iff (a = assign e)
    ⟨fun h => h ▸ isBest_assign e, fun h => h.unique (isBest_assign e)⟩

end WorkerAssignment

open WorkerAssignment in
theorem «R08-R1» : ∀ e : Economy, IsBest e (assign e) := isBest_assign
