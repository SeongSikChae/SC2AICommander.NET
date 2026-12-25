import Oracles.Wire
import Oracles.Generate

open FeatureTransform

def main : List String → IO UInt32 :=
  Conformance.oracleMain Wire.scaledQuantityCodec Generate.genScaledQuantity IsRestored
