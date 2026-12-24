import Oracles.Wire
import Oracles.Generate

open ResourceLedger

def main : List String → IO UInt32 := Conformance.oracleMain Wire.supplyVerdictCodec Generate.genQuestion IsSupplyVerdict
