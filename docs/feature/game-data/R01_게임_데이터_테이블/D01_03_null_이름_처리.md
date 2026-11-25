---
상태: 유효
---

# D01_03 null 이름 처리

## 상황

스펙 검토 1회차 지적 4. `R01-R6`은 "테이블에 없는 이름을 주면 예외 없이 없음을 돌려준다"고만 적어 null을 빼지 않았고, 계약 `C01-I1`은 `Find…`에 null을 주면 `ArgumentNullException`을 던진다고 적었다. 요구사항만 읽으면 null이 예외인지 알 수 없어, 구현과 검증이 어느 쪽을 따를지 갈린다. 관련 항목: `R01-R6`, `R01-R9`, `C01-I1`. 사용자가 "B: 요구 따로 추가"를 골랐다.

## 전제

- 없음

## 결정

- `R01-R6`의 대상을 null이 아닌 이름으로 좁힌다.
- 이름 찾기(유닛·업그레이드·버프)에 null을 주면 `ArgumentNullException`을 던지는 것을 따로 요구사항 `R01-R9`로 두고 수용 기준 `R01-A9`를 둔다.

## 이유

- 사용자가 말하지 않음

## 버린 안

| 안 | 버린 이유 |
| --- | --- |
| A: `R01-R6` 끝에 "null 이름이면 `ArgumentNullException`"을 덧붙인다(요구사항 한 줄에 요구 둘) | 사용자가 말하지 않음 |
| C: null도 예외 없이 없음을 돌려주고 계약 오류 표에서 `ArgumentNullException`을 뺀다 | 사용자가 말하지 않음 |

## 경위

- 없음

## 코드

- `src/SC2AICommander.GameData/GameDataTable.cs`(`FindUnit`·`FindUpgrade`·`FindBuff`의 `ArgumentNullException.ThrowIfNull`)
