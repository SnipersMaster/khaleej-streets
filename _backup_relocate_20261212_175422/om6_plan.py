# Placements of the six Oman places added on 2026-12-12 (game x east, z south, metres), shared by their modules,
# om6_world.py (regions, tiles, landmark radii) and the game's bench viewpoints.
AQAR = (3445.0, 1160.0)        # Harat Al Aqar, the old mud-brick quarter beside Nizwa Fort (fort at 3365, 1085)
SOHAR = (3320.0, 425.0)        # Sohar Corniche: beach promenade, Sohar Fort, fish market (the sea is east)
AKHDAR = (3270.0, 1350.0)      # Jabal Al Akhdar: Saiq plateau rim, rose and pomegranate terraces, Diana's Point
HIKMAN = (3440.0, 1395.0)      # Barr Al Hikman: tidal mudflats, salt flats, fishing camp, bird hide (the sea is east/south)
DIMANIYAT = (3560.0, 320.0)    # Ad Dimaniyat Islands: limestone islands, turtle beach, reef, ranger post (open sea)
MUGHSAIL = (2445.0, 1895.0)    # Al Mughsail beach, Kahf Al Marneef and the blowholes (existing landmark, rebuilt)

def local(origin, gx, gz):
    """game (x, z) -> Blender (x, y) of a module placed at origin with sc = 1"""
    return (gx - origin[0], -(gz - origin[1]))

def game(origin, bx, by):
    return (origin[0] + bx, origin[1] - by)
