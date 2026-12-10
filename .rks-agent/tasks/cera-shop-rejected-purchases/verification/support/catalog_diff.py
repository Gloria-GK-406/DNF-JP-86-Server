"""Compare two cera shop catalog audit TSVs (baseline vs task) product by product."""
import csv
import sys
from collections import Counter

csv.field_size_limit(10**9)


def load(path):
    with open(path, encoding="utf-8") as f:
        rows = list(csv.DictReader(f, delimiter="\t", quoting=csv.QUOTE_NONE))
    return {r["product"]: r for r in rows}


def refused(r):
    return r["rejection"] != "None"


def reason(r):
    d = r["detail"]
    if "[usable period]" in d:
        return "usable period"
    if "[daily purchase limit]" in d:
        return "daily purchase limit"
    if "Unimplemented catalog purchase restriction" in d:
        return "not stackable buy"
    if d.startswith("Item ") and ": service or ." in d:
        return "service component"
    return d.split(":")[0] if d else r["rejection"]


base, task = load(sys.argv[1]), load(sys.argv[2])
assert base.keys() == task.keys(), "product sets differ"
b_ref = {k for k, r in base.items() if refused(r)}
t_ref = {k for k, r in task.items() if refused(r)}
fixed = sorted(b_ref - t_ref, key=int)
new = sorted(t_ref - b_ref, key=int)
still = sorted(b_ref & t_ref, key=int)
changed = [k for k in still if (base[k]["rejection"], base[k]["detail"]) != (task[k]["rejection"], task[k]["detail"])]

print(f"products: {len(base)}")
print(f"refused baseline: {len(b_ref)}  task: {len(t_ref)}")
print(f"newly accepted: {len(fixed)}  newly refused: {len(new)}  still refused: {len(still)}  still refused with changed reason: {len(changed)}")
print("newly accepted by baseline reason:", dict(Counter(reason(base[k]) for k in fixed)))
print("still refused by task reason:", dict(Counter(reason(task[k]) for k in still)))
for k in new:
    print("NEW", k, task[k]["category"], task[k]["rejection"], task[k]["detail"])
for k in changed:
    print("CHANGED", k, base[k]["detail"], "=>", task[k]["detail"])
print("STILL")
for k in still:
    r = task[k]
    print("\t".join([k, r["category"], r["item"], r["name"], r["rejection"], r["detail"][:160]]))
