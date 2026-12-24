import Oracles.Wire
import Oracles.Generate

open ProductionTiming

def main : List String → IO UInt32 := Conformance.oracleMain Wire.progressCodec Generate.genMoment IsProgress
