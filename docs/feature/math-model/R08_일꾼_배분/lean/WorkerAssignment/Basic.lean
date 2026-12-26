namespace WorkerAssignment

/-- `f 0 + ... + f (n - 1)`. -/
def sumTo : Nat → (Nat → Nat) → Nat
  | 0, _ => 0
  | n + 1, f => sumTo n f + f n

theorem sumTo_congr {n : Nat} {f g : Nat → Nat} (h : ∀ k < n, f k = g k) : sumTo n f = sumTo n g := by
  induction n with
  | zero => rfl
  | succ n ih => simp only [sumTo, ih fun k hk => h k (by omega), h n (by omega)]

theorem sumTo_pair_le {n : Nat} {f g f' g' : Nat → Nat} (h : ∀ k < n, f' k + g' k ≤ f k + g k) :
    sumTo n f' + sumTo n g' ≤ sumTo n f + sumTo n g := by
  induction n with
  | zero => simp [sumTo]
  | succ n ih =>
    have := ih fun k hk => h k (by omega)
    have := h n (by omega)
    simp only [sumTo]; omega

theorem exists_lt_of_sumTo_lt {n : Nat} {f g : Nat → Nat} (h : sumTo n f < sumTo n g) :
    ∃ k < n, f k < g k := by
  induction n with
  | zero => simp [sumTo] at h
  | succ n ih =>
    by_cases last : f n < g n
    · exact ⟨n, by omega, last⟩
    · simp only [sumTo] at h
      obtain ⟨k, hk, lt⟩ := ih (by omega)
      exact ⟨k, by omega, lt⟩

theorem sumTo_lt {n i : Nat} {f g : Nat → Nat} (le : ∀ k < n, f k ≤ g k) (inside : i < n) (lt : f i < g i) :
    sumTo n f < sumTo n g := by
  induction n with
  | zero => omega
  | succ n ih =>
    have last := le n (by omega)
    simp only [sumTo]
    by_cases same : i = n
    · subst same
      have := sumTo_pair_le (n := i) (f := g) (g := fun _ => 0) (f' := f) (g' := fun _ => 0)
        fun k hk => by have := le k (by omega); omega
      omega
    · have := ih (fun k hk => le k (by omega)) (by omega)
      omega

theorem exists_lt_of_sumTo_le {n i : Nat} {f g : Nat → Nat} (h : sumTo n f ≤ sumTo n g) (inside : i < n)
    (lt : g i < f i) : ∃ k < n, f k < g k := by
  refine Classical.byContradiction fun none => ?_
  have le : ∀ k < n, g k ≤ f k := fun k hk => by
    refine Nat.le_of_not_lt fun more => none ⟨k, hk, more⟩
  have := sumTo_lt le inside lt
  omega

/-- One worker less at `i` and one more at `j`. -/
def moved (x : Nat → Nat) (i j k : Nat) : Nat := if k = i then x k - 1 else if k = j then x k + 1 else x k

theorem sumTo_moved {n i j : Nat} {x : Nat → Nat} (weight : Nat → Nat) (hi : i < n) (hj : j < n)
    (apart : i ≠ j) (some : 0 < x i) :
    sumTo n (fun k => weight k * moved x i j k) + weight i = sumTo n (fun k => weight k * x k) + weight j := by
  have before : ∀ m, m ≤ i → m ≤ j →
      sumTo m (fun k => weight k * moved x i j k) = sumTo m (fun k => weight k * x k) := fun m _ _ =>
    sumTo_congr fun k hk => by simp [moved, show k ≠ i by omega, show k ≠ j by omega]
  have less : weight i * (x i - 1) + weight i = weight i * x i := by
    obtain ⟨c, hc⟩ : ∃ c, x i = c + 1 := ⟨x i - 1, by omega⟩
    simp [hc, Nat.mul_add]
  have more : weight j * (x j + 1) = weight j * x j + weight j := by simp [Nat.mul_add]
  have partly : ∀ m, sumTo m (fun k => weight k * moved x i j k) + (if i < m then weight i else 0) =
      sumTo m (fun k => weight k * x k) + (if j < m then weight j else 0) := by
    intro m
    induction m with
    | zero => simp [sumTo]
    | succ m ih =>
      simp only [sumTo]
      by_cases isI : m = i
      · subst isI
        simp only [moved, ite_true] at ih ⊢
        by_cases jm : j < m <;> simp [jm, show j < m + 1 ↔ j < m by omega] at ih ⊢ <;> omega
      · by_cases isJ : m = j
        · subst isJ
          simp only [moved, isI, ite_false, ite_true] at ih ⊢
          by_cases im : i < m <;> simp [im, show i < m + 1 ↔ i < m by omega] at ih ⊢ <;> omega
        · simp only [moved, isI, isJ, ite_false] at ih ⊢
          simp only [show i < m + 1 ↔ i < m by omega, show j < m + 1 ↔ j < m by omega]
          omega
  have := partly n
  simpa [hi, hj] using this

end WorkerAssignment
