"""Unit tests for pink_pixels on synthetic stills (no Unity): python -m unittest discover tools/qa"""
import os
import sys
import tempfile
import unittest

import numpy as np
from PIL import Image

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import pink_pixels  # noqa: E402


def still(colour):
    path = os.path.join(tempfile.mkdtemp(), "s.png")
    a = np.full((60, 60, 3), (232, 220, 206), np.uint8)
    a[10:30, 10:30] = colour
    Image.fromarray(a).save(path)
    return path


class PinkPixelsTest(unittest.TestCase):
    def test_old_visa_ink_is_pink(self):
        self.assertEqual(len(pink_pixels.regions(still((187, 115, 129)))), 1)

    def test_new_visa_ink_is_not_pink(self):
        self.assertEqual(pink_pixels.regions(still((90, 42, 30))), [])

    def test_pale_lilac_paper_is_not_pink(self):
        self.assertEqual(pink_pixels.regions(still((200, 175, 182))), [])


if __name__ == "__main__":
    unittest.main()
