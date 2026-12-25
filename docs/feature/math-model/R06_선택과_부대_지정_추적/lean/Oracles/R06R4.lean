import SelectionTracking.OutOfRange
import Oracles.Wire
import Oracles.Generate

open SelectionTracking

def main : List String → IO UInt32 :=
  Conformance.oracleMain Wire.outOfRangeCodec Generate.genEvents IsOutOfRange
