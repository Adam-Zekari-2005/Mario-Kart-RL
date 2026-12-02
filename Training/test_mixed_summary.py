import csv
import tempfile
import unittest
from pathlib import Path
from analyze_mixed import summarize

class MixedSummaryTests(unittest.TestCase):
    def test_failures_are_not_hidden_by_completed_only_averages(self):
        with tempfile.TemporaryDirectory() as folder:
            path=Path(folder)/"races.csv"
            fields=["run","finished","finish_rank","field_size","seconds","collisions","grass_seconds","stationary_seconds","seed","policy"]
            with path.open("w",newline="",encoding="utf-8") as output:
                writer=csv.DictWriter(output,fieldnames=fields);writer.writeheader()
                for done,rank,seconds,seed in [(1,1,80,42),(0,0,300,43)]:
                    writer.writerow(dict(run="candidate",finished=done,finish_rank=rank,field_size=7,seconds=seconds,
                                         collisions=2,grass_seconds=3,stationary_seconds=4,seed=seed,policy="ppo"))
            result=summarize(path)["candidate"]
            self.assertEqual(result["races"],2)
            self.assertEqual(result["finish_rate"],.5)
            self.assertEqual(result["win_rate"],.5)
            self.assertEqual(result["mean_rank_dnf_last_plus_one"],4.5)
            self.assertEqual(result["mean_finish_seconds"],80)

if __name__=="__main__":
    unittest.main()
