"""Interchangeable layers for photo based characters.

Every layer is rendered on the same rig and the same frames as the built-in cast, so any
combination stays consistent in every animation. Region materials are rendered light grey and a
second pass stores which region covers each pixel; the app multiplies in the person's colours."""
HAIRS = ["buzz", "short", "messy", "swept", "curly", "bob", "long", "ponytail"]
LONG = {"bob", "long", "ponytail"}          # these also need a layer behind the body
OUTFITS = {
    "hoodie": dict(top="hoodie", bottom="jeans", cordAccent=1),
    "tee": dict(top="tee", bottom="jeans"),
    "jacket": dict(top="jacket", bottom="jeans"),
    "dress": dict(top="sweater", bottom="skirt"),
    "shorts": dict(top="tee", bottom="shorts"),
}
SKIP = {"game", "read", "sing"}
REGIONS = {"base": ("skin", "shoes", "hair"), "outfit": ("top", "bottom", "accent")}
NEUTRAL = dict(skin="#cccccc", hair="#cccccc", top="#cccccc", bottom="#cccccc", shoes="#cccccc", accent="#cccccc", eye="#46302a", eyeLight="#a87452", blush="#e9a093")
