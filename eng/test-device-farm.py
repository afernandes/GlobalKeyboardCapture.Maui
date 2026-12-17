import runpy
import unittest
from pathlib import Path

validate = runpy.run_path(str(Path(__file__).with_name("validate-device-farm.py")))["validate"]


class DeviceFarmTests(unittest.TestCase):
    def setUp(self):
        self.settings = dict(ENABLED="true", PROJECT="project", PROVIDER="provider",
                             ACCOUNT="account", BUCKET="gs://results",
                             FIRST="model=a,version=32", SECOND="model=b,version=33")
        self.catalog = [
            dict(id="a", form="PHYSICAL", manufacturer="Alpha", supportedVersionIds=["32"]),
            dict(id="b", form="PHYSICAL", manufacturer="Beta", supportedVersionIds=["33"]),
        ]

    def test_validate_distinct_physical_models_accepts(self):
        validate(self.settings, self.catalog)

    def test_validate_invalid_settings_rejects_before_auth(self):
        for override in (dict(ENABLED="false"), dict(ACCOUNT=""), dict(BUCKET="local"),
                         dict(SECOND="model=a,version=33"), dict(SECOND="model=b,version=32")):
            with self.subTest(override=override), self.assertRaises(ValueError):
                validate(self.settings | override)

    def test_validate_incompatible_devices_rejects(self):
        for override in (dict(form="VIRTUAL"), dict(manufacturer="alpha"),
                         dict(supportedVersionIds=["34"]), dict(id="c")):
            with self.subTest(override=override), self.assertRaises(ValueError):
                validate(self.settings, [self.catalog[0], self.catalog[1] | override])


if __name__ == "__main__":
    unittest.main()
