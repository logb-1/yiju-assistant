import numpy as np
import pandas as pd
import joblib
from pathlib import Path
from sklearn.ensemble import HistGradientBoostingRegressor

root = Path(__file__).parent
data = root.parent / "data" / "csv"
heroes = pd.read_csv(next(data.glob("*主赛季*")), encoding="utf-8-sig")
traits = pd.read_csv(next(data.glob("羁绊_49*")), encoding="utf-8-sig")
levels = {str(row.checkId): list(map(int, str(row.档位人数).split("|"))) for row in traits.itertuples()}
tags = [set((str(a)+"|"+str(b)).split("|"))-{"-1","0","nan"} for a,b in zip(heroes.种族ID,heroes.职业ID)]
print("missing",set.union(*tags)-levels.keys())
membership = np.array([[key in group for key in levels] for group in tags],int)
thresholds = np.zeros((len(levels), 10))
for i, values in enumerate(levels.values()):
    for value in values:
        thresholds[i,value:] += 1
hp = heroes.生命值.to_numpy()
armor = (heroes.护甲.to_numpy()+heroes.魔抗.to_numpy())/2
dps = (heroes.攻击力*heroes.攻速).to_numpy()
cost = heroes.费用.to_numpy()

def features(board, candidates):
    counts = membership[board].sum(axis=0)
    added = thresholds[np.arange(len(levels)),counts+1]-thresholds[np.arange(len(levels)),counts]
    matches = membership[candidates]
    return np.column_stack([hp[candidates],armor[candidates],dps[candidates],cost[candidates],
                            matches @ counts, matches @ added])

def generate(seed,n):
    rng = np.random.default_rng(seed)
    rows = []
    boards = []
    for _ in range(n):
        ids = rng.choice(len(heroes),rng.integers(3,8)+5,replace=False)
        board, choices = ids[:-5],ids[-5:]
        rows.append(features(board,choices))
        boards.append((board,choices))
    x = np.vstack(rows)
    health,defense,damage,price,overlap,bonus = x.T
    score = health*(1+defense/100)/1000 + damage/60 - price*0.15 + overlap*0.12 + bonus*1.8
    return x,score,boards

if __name__ == "__main__":
    x,y,_ = generate(19,6000)
    model = HistGradientBoostingRegressor(max_iter=80,random_state=19).fit(x,y)
    path = root/"model.joblib"
    joblib.dump(model,path)
    x,y,boards = generate(20,1000)
    pred = joblib.load(path).predict(x).reshape(-1,5)
    truth = y.reshape(-1,5)
    best = pred.argmax(axis=1)
    print("hit",np.mean(truth.max(axis=1)==truth[np.arange(len(best)),best]),"mae",np.abs(pred-truth).mean())
    print("baseline",np.mean(truth.max(axis=1)==truth[np.arange(len(best),),x[:,3].reshape(-1,5).argmax(axis=1)]))
    names = heroes.名称+"("+heroes.英雄ID.astype(str)+")"
    result = []
    for i,(board,choices) in enumerate(boards):
        for j in np.argsort(-pred[i]):
            result.append([i+1,"、".join(names.iloc[board]),names.iloc[choices[j]],round(pred[i,j],4),round(truth[i,j],4)])
    pd.DataFrame(result,columns=["棋盘","已有棋子","候选","预测分","规则分"]).to_csv(root/"验证.csv",index=False,encoding="utf-8-sig")
