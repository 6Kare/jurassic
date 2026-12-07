// Promise chains, Promise.all/allSettled/any/race, withResolvers, then/catch/finally.
function run() {
    let total = 0;
    const work = [];
    for (let i = 0; i < 2000; i++) {
        work.push(Promise.resolve(i).then(v => v * 2).then(v => { total += v; return v; }).finally(() => { total += 1; }));
        if (i % 10 === 0) work.push(Promise.reject(new Error('x')).catch(() => { total += 2; }));
    }
    const groups = [];
    for (let i = 0; i < 300; i++) {
        const items = [Promise.resolve(i), i + 1, new Promise(resolve => resolve(i + 2))];
        groups.push(Promise.all(items).then(v => { total += v.length; }));
        groups.push(Promise.allSettled([Promise.reject(1), Promise.resolve(2)]).then(v => { total += v.length; }));
        groups.push(Promise.race(items).then(v => { total += v; }));
        groups.push(Promise.any([Promise.reject(0), Promise.resolve(3)]).then(v => { total += v; }));
        const { promise, resolve } = Promise.withResolvers();
        groups.push(promise.then(v => { total += v; }));
        resolve(4);
    }
    return Promise.all(work.concat(groups)).then(() => total);
}
let result;
run().then(r => { result = r; });

function benchmarkCheck() {
    const actual = JSON.stringify(result);
    if (actual !== "4048850")
        throw new Error('wrong result: ' + actual);
}
