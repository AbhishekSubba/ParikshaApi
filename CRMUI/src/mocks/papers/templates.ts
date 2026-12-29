import { nearbyWrong, num, pick, plain, signed, tex, unit } from './helpers';

/** A question written in two languages. Numbers and formulas are the same in both. */
export interface Bilingual {
  en: string;
  hi: string;
}

/** One question before it is turned into a Question. Options are numbers shown with `show`. */
export interface Draft {
  topic: string;
  stem: Bilingual;
  answer: number;
  show: (value: number) => string;
  /** Three wrong options. Left out, they are worked out from the answer. */
  wrong?: [number, number, number];
  /** The working. Maths and numbers only, so it reads the same in both languages. */
  solution: string;
}

/** A template makes a different question for each variant number. */
export type Template = (variant: number) => Draft;

const wrongOf = (draft: Draft): [number, number, number] => draft.wrong ?? nearbyWrong(draft.answer);
export { wrongOf };

// ------------------------------------------------------------------ Physics

export const physicsSingle: Template[] = [
  (v) => {
    const a = pick([2, 3, 4, 5], v);
    const t = pick([4, 6, 8, 10], v + 1);
    const s = (a * t * t) / 2;
    return {
      topic: 'Kinematics',
      stem: {
        en: `A car starts from rest and moves with a uniform acceleration of ${a} m/s². The distance it covers in ${t} s is:`,
        hi: `एक कार विरामावस्था से ${a} m/s² के एकसमान त्वरण से चलना प्रारंभ करती है। ${t} s में उसके द्वारा तय की गई दूरी है:`,
      },
      answer: s,
      show: unit('m'),
      solution: `s = ½at² = ½ × ${a} × ${t}² = ${num(s)} m`,
    };
  },
  (v) => {
    const m = pick([2, 4, 5, 8], v);
    const k = pick([3, 4, 5, 6], v + 1);
    const force = m * k;
    return {
      topic: 'Laws of Motion',
      stem: {
        en: `A force of ${force} N acts on a body of mass ${m} kg lying on a smooth horizontal surface. The acceleration produced is:`,
        hi: `${m} kg द्रव्यमान की एक वस्तु चिकनी क्षैतिज सतह पर रखी है। उस पर ${force} N का बल लगाने पर उत्पन्न त्वरण है:`,
      },
      answer: k,
      show: unit('m/s²'),
      solution: `a = F / m = ${force} / ${m} = ${k} m/s²`,
    };
  },
  (v) => {
    const m = pick([2, 4, 6, 10], v + 2);
    const speed = pick([2, 3, 4, 5], v);
    const ke = (m * speed * speed) / 2;
    return {
      topic: 'Work, Energy and Power',
      stem: {
        en: `A body of mass ${m} kg moves with a speed of ${speed} m/s. Its kinetic energy is:`,
        hi: `${m} kg द्रव्यमान की एक वस्तु ${speed} m/s की चाल से गतिमान है। उसकी गतिज ऊर्जा है:`,
      },
      answer: ke,
      show: unit('J'),
      solution: `KE = ½mv² = ½ × ${m} × ${speed}² = ${num(ke)} J`,
    };
  },
  (v) => {
    const u = pick([10, 20, 30, 40], v + 1);
    const h = (u * u) / 20;
    return {
      topic: 'Kinematics',
      stem: {
        en: `A ball is thrown vertically upwards with a speed of ${u} m/s. Taking g = 10 m/s², the maximum height it reaches is:`,
        hi: `एक गेंद को ${u} m/s की चाल से ऊर्ध्वाधर ऊपर की ओर फेंका जाता है। g = 10 m/s² लेने पर वह अधिकतम कितनी ऊँचाई तक पहुँचेगी?`,
      },
      answer: h,
      show: unit('m'),
      solution: `H = u² / 2g = ${u}² / 20 = ${num(h)} m`,
    };
  },
  (v) => {
    const volts = pick([20, 40, 60, 100], v);
    const ohms = pick([10, 20, 40, 50], v + 1);
    const watts = (volts * volts) / ohms;
    return {
      topic: 'Current Electricity',
      stem: {
        en: `A heater of resistance ${ohms} Ω is connected to a ${volts} V supply. The power dissipated is:`,
        hi: `${ohms} Ω प्रतिरोध का एक हीटर ${volts} V की आपूर्ति से जोड़ा गया है। उसमें क्षयित शक्ति है:`,
      },
      answer: watts,
      show: unit('W'),
      solution: `P = V² / R = ${volts}² / ${ohms} = ${num(watts)} W`,
    };
  },
  (v) => {
    const [r1, r2] = pick(
      [
        [6, 3],
        [12, 4],
        [20, 5],
        [30, 6],
      ] as const,
      v,
    );
    const eq = (r1 * r2) / (r1 + r2);
    return {
      topic: 'Current Electricity',
      stem: {
        en: `Two resistors of ${r1} Ω and ${r2} Ω are connected in parallel. Their equivalent resistance is:`,
        hi: `${r1} Ω और ${r2} Ω के दो प्रतिरोध समान्तर क्रम में जुड़े हैं। उनका तुल्य प्रतिरोध है:`,
      },
      answer: eq,
      show: unit('Ω'),
      solution: `R = (${r1} × ${r2}) / (${r1} + ${r2}) = ${num(eq)} Ω`,
    };
  },
  (v) => {
    const [f, u] = pick(
      [
        [10, 15],
        [20, 30],
        [15, 20],
        [12, 20],
      ] as const,
      v + 1,
    );
    const image = (f * u) / (u - f);
    return {
      topic: 'Ray Optics',
      stem: {
        en: `A convex lens of focal length ${f} cm forms an image of an object placed ${u} cm in front of it. The image distance is:`,
        hi: `${f} cm फोकस दूरी के एक उत्तल लेंस के सामने ${u} cm पर रखी वस्तु का प्रतिबिंब बनता है। प्रतिबिंब की दूरी है:`,
      },
      answer: image,
      show: unit('cm'),
      solution: `1/v = 1/f + 1/u with u = −${u} cm, so v = ${f} × ${u} / (${u} − ${f}) = ${num(image)} cm`,
    };
  },
  (v) => {
    const mass = pick([50, 100, 200, 250], v);
    const rise = pick([10, 20, 30, 40], v + 1);
    const q = mass * rise;
    return {
      topic: 'Thermal Properties of Matter',
      stem: {
        en: `How much heat is needed to raise the temperature of ${mass} g of water by ${rise} °C? (Specific heat of water = 1 cal/g °C)`,
        hi: `${mass} g जल का ताप ${rise} °C बढ़ाने के लिए कितनी ऊष्मा चाहिए? (जल की विशिष्ट ऊष्मा = 1 cal/g °C)`,
      },
      answer: q,
      show: unit('cal'),
      solution: `Q = mcΔT = ${mass} × 1 × ${rise} = ${num(q)} cal`,
    };
  },
];

export const physicsNumerical: Template[] = [
  (v) => {
    const u = pick([10, 20, 30, 40], v);
    const time = u / 5;
    return {
      topic: 'Kinematics',
      stem: {
        en: `A stone is thrown vertically upwards with a speed of ${u} m/s. Taking g = 10 m/s², the time it takes to return to the thrower, in seconds, is ______.`,
        hi: `एक पत्थर को ${u} m/s की चाल से ऊर्ध्वाधर ऊपर फेंका जाता है। g = 10 m/s² लेने पर उसके फेंकने वाले के पास लौटने में लगा समय (सेकंड में) ______ है।`,
      },
      answer: time,
      show: plain,
      solution: `T = 2u / g = 2 × ${u} / 10 = ${num(time)} s`,
    };
  },
  (v) => {
    const current = pick([2, 3, 4], v);
    const ohms = pick([5, 10], v + 1);
    const seconds = pick([10, 20], v + 2);
    const heat = current * current * ohms * seconds;
    return {
      topic: 'Current Electricity',
      stem: {
        en: `A current of ${current} A flows through a ${ohms} Ω resistor for ${seconds} s. The heat produced, in joules, is ______.`,
        hi: `${ohms} Ω के प्रतिरोधक से ${seconds} s तक ${current} A की धारा प्रवाहित होती है। उत्पन्न ऊष्मा (जूल में) ______ है।`,
      },
      answer: heat,
      show: plain,
      solution: `H = I²Rt = ${current}² × ${ohms} × ${seconds} = ${num(heat)} J`,
    };
  },
  (v) => {
    const f = pick([25, 20, 50, 10], v);
    const power = 100 / f;
    return {
      topic: 'Ray Optics',
      stem: {
        en: `The focal length of a convex lens is ${f} cm. Its power, in dioptres, is ______.`,
        hi: `एक उत्तल लेंस की फोकस दूरी ${f} cm है। उसकी क्षमता (डायोप्टर में) ______ है।`,
      },
      answer: power,
      show: plain,
      solution: `P = 100 / f(cm) = 100 / ${f} = ${num(power)} D`,
    };
  },
];

// ---------------------------------------------------------------- Chemistry

export const chemistrySingle: Template[] = [
  (v) => {
    const [name, molar, mass] = pick(
      [
        ['NaOH', 40, 80],
        ['H₂SO₄', 98, 196],
        ['CaCO₃', 100, 250],
        ['H₂O', 18, 90],
      ] as const,
      v,
    );
    const moles = mass / molar;
    return {
      topic: 'Some Basic Concepts of Chemistry',
      stem: {
        en: `The number of moles in ${mass} g of ${name} (molar mass ${molar} g/mol) is:`,
        hi: `${name} (मोलर द्रव्यमान ${molar} g/mol) के ${mass} g में मोलों की संख्या है:`,
      },
      answer: moles,
      show: unit('mol'),
      solution: `n = mass / molar mass = ${mass} / ${molar} = ${num(moles)} mol`,
    };
  },
  (v) => {
    const [n, litres] = pick(
      [
        [1, 2],
        [2, 4],
        [3, 2],
        [0.5, 0.25],
      ] as const,
      v + 1,
    );
    const molarity = n / litres;
    return {
      topic: 'Solutions',
      stem: {
        en: `${num(n)} mol of a solute is dissolved in ${num(litres)} L of solution. The molarity of the solution is:`,
        hi: `किसी विलेय के ${num(n)} mol को ${num(litres)} L विलयन में घोला गया है। विलयन की मोलरता है:`,
      },
      answer: molarity,
      show: unit('M'),
      solution: `M = n / V = ${num(n)} / ${num(litres)} = ${num(molarity)} M`,
    };
  },
  (v) => {
    const [conc, ph] = pick(
      [
        ['0.1', 1],
        ['0.01', 2],
        ['0.001', 3],
        ['0.0001', 4],
      ] as const,
      v,
    );
    return {
      topic: 'Ionic Equilibrium',
      stem: {
        en: `The pH of a ${conc} M HCl solution (complete dissociation) is:`,
        hi: `${conc} M HCl विलयन (पूर्ण वियोजन) का pH है:`,
      },
      answer: ph,
      show: plain,
      wrong: [ph + 1, ph + 2, ph >= 2 ? ph - 1 : ph + 3],
      solution: `[H⁺] = ${conc} M, so pH = −log(${conc}) = ${ph}`,
    };
  },
  (v) => {
    const mass = pick([16, 32, 64, 8], v);
    const litres = (mass / 32) * 22.4;
    return {
      topic: 'States of Matter',
      stem: {
        en: `The volume occupied at STP by ${mass} g of oxygen gas (O₂, molar mass 32 g/mol) is: (Molar volume at STP = 22.4 L)`,
        hi: `STP पर ${mass} g ऑक्सीजन गैस (O₂, मोलर द्रव्यमान 32 g/mol) का आयतन है: (STP पर मोलर आयतन = 22.4 L)`,
      },
      answer: litres,
      show: unit('L'),
      solution: `n = ${mass} / 32 mol, so V = n × 22.4 = ${num(litres)} L`,
    };
  },
  (v) => {
    const [el, compound, state] = pick(
      [
        ['Mn', 'KMnO₄', 7],
        ['Cr', 'K₂Cr₂O₇', 6],
        ['S', 'H₂SO₄', 6],
        ['N', 'HNO₃', 5],
        ['Cl', 'HClO₄', 7],
        ['P', 'H₃PO₄', 5],
      ] as const,
      v + 2,
    );
    return {
      topic: 'Redox Reactions',
      stem: {
        en: `The oxidation state of ${el} in ${compound} is:`,
        hi: `${compound} में ${el} की ऑक्सीकरण अवस्था है:`,
      },
      answer: state,
      show: signed,
      wrong: [state - 1, state + 1, state - 2],
      solution: `The charges of all the atoms in ${compound} add up to zero, which gives ${el} = +${state}`,
    };
  },
  (v) => {
    const [ion, unpaired] = pick(
      [
        ['Fe²⁺', 4],
        ['Mn²⁺', 5],
        ['Cr³⁺', 3],
        ['Cu²⁺', 1],
        ['Ni²⁺', 2],
      ] as const,
      v,
    );
    return {
      topic: 'Structure of Atom',
      stem: {
        en: `The number of unpaired electrons in the free ${ion} ion is:`,
        hi: `मुक्त ${ion} आयन में अयुग्मित इलेक्ट्रॉनों की संख्या है:`,
      },
      answer: unpaired,
      show: plain,
      wrong: [unpaired + 1, unpaired + 2, unpaired >= 2 ? unpaired - 1 : unpaired + 3],
      solution: `Fill the d orbitals of ${ion} one electron at a time (Hund's rule). The count of unpaired electrons is ${unpaired}.`,
    };
  },
  (v) => {
    const carbon = pick([6, 12, 24, 36], v + 1);
    const co2 = (carbon * 44) / 12;
    return {
      topic: 'Some Basic Concepts of Chemistry',
      stem: {
        en: `Carbon burns completely in oxygen: C + O₂ → CO₂. The mass of CO₂ formed from ${carbon} g of carbon is: (C = 12, O = 16)`,
        hi: `कार्बन ऑक्सीजन में पूर्णतः जलता है: C + O₂ → CO₂। ${carbon} g कार्बन से बनने वाली CO₂ का द्रव्यमान है: (C = 12, O = 16)`,
      },
      answer: co2,
      show: unit('g'),
      solution: `12 g of C gives 44 g of CO₂, so ${carbon} g gives ${carbon} × 44 / 12 = ${num(co2)} g`,
    };
  },
  (v) => {
    const [m1, v2, m2] = pick(
      [
        [10, 500, 2],
        [6, 300, 2],
        [12, 600, 3],
        [5, 250, 2],
      ] as const,
      v + 3,
    );
    const v1 = (m2 * v2) / m1;
    return {
      topic: 'Solutions',
      stem: {
        en: `What volume of ${m1} M HCl is needed to prepare ${v2} mL of ${m2} M HCl by dilution?`,
        hi: `तनुकरण द्वारा ${v2} mL ${m2} M HCl बनाने के लिए ${m1} M HCl का कितना आयतन चाहिए?`,
      },
      answer: v1,
      show: unit('mL'),
      solution: `M₁V₁ = M₂V₂, so V₁ = ${m2} × ${v2} / ${m1} = ${num(v1)} mL`,
    };
  },
];

export const chemistryNumerical: Template[] = [
  (v) => {
    const [name, sigma] = pick(
      [
        ['ethane (C₂H₆)', 7],
        ['ethene (C₂H₄)', 5],
        ['ethyne (C₂H₂)', 3],
        ['propane (C₃H₈)', 10],
      ] as const,
      v,
    );
    return {
      topic: 'Chemical Bonding',
      stem: {
        en: `The number of sigma (σ) bonds in ${name} is ______.`,
        hi: `${name} में सिग्मा (σ) आबंधों की संख्या ______ है।`,
      },
      answer: sigma,
      show: plain,
      solution: `Count every C–H bond and every C–C bond. Each single bond is one σ bond, and each double or triple bond has one σ bond. Total = ${sigma}.`,
    };
  },
  (v) => {
    const [conc, ph] = pick(
      [
        ['0.001', 11],
        ['0.01', 12],
        ['0.0001', 10],
      ] as const,
      v,
    );
    return {
      topic: 'Ionic Equilibrium',
      stem: {
        en: `The pH of a ${conc} M NaOH solution at 25 °C is ______.`,
        hi: `25 °C पर ${conc} M NaOH विलयन का pH ______ है।`,
      },
      answer: ph,
      show: plain,
      solution: `pOH = −log(${conc}) = ${14 - ph}, so pH = 14 − ${14 - ph} = ${ph}`,
    };
  },
  (v) => {
    const [name, molar] = pick(
      [
        ['glucose (C₆H₁₂O₆)', 180],
        ['sucrose (C₁₂H₂₂O₁₁)', 342],
        ['urea (CH₄N₂O)', 60],
        ['ethanol (C₂H₆O)', 46],
      ] as const,
      v + 1,
    );
    return {
      topic: 'Some Basic Concepts of Chemistry',
      stem: {
        en: `The molar mass of ${name} in g/mol is ______. (C = 12, H = 1, N = 14, O = 16)`,
        hi: `${name} का मोलर द्रव्यमान (g/mol में) ______ है। (C = 12, H = 1, N = 14, O = 16)`,
      },
      answer: molar,
      show: plain,
      solution: `Add the atomic masses of every atom in ${name}: ${molar} g/mol`,
    };
  },
];

// -------------------------------------------------------------- Mathematics

const coef = (value: number): string => (value === 1 ? '' : String(value));
const plusMinus = (value: number): string => (value < 0 ? `- ${-value}` : `+ ${value}`);

export const mathsSingle: Template[] = [
  (v) => {
    const a = pick([1, 2, 3], v);
    const b = pick([4, -2, 5, 3], v + 1);
    const c = pick([2, 3, 4, 1], v + 2);
    const slope = 2 * a * c + b;
    const f = `f(x) = ${coef(a)}x^2 ${plusMinus(b)}x`;
    return {
      topic: 'Differentiation',
      stem: {
        en: `If ${tex(f)}, then ${tex(`f'(${c})`)} is equal to:`,
        hi: `यदि ${tex(f)} है, तो ${tex(`f'(${c})`)} का मान है:`,
      },
      answer: slope,
      show: plain,
      wrong: [slope + 2, slope - 3, slope * 2],
      solution: `f′(x) = ${2 * a}x ${plusMinus(b)}, so f′(${c}) = ${2 * a} × ${c} ${plusMinus(b)} = ${slope}`,
    };
  },
  (v) => {
    const a = pick([2, 3, 5], v);
    const d = pick([2, 3, 4], v + 1);
    const n = pick([10, 12, 20], v + 2);
    const sum = (n * (2 * a + (n - 1) * d)) / 2;
    return {
      topic: 'Sequences and Series',
      stem: {
        en: `The sum of the first ${n} terms of an arithmetic progression with first term ${a} and common difference ${d} is:`,
        hi: `प्रथम पद ${a} और सार्वअंतर ${d} वाली समांतर श्रेणी के प्रथम ${n} पदों का योग है:`,
      },
      answer: sum,
      show: plain,
      solution: `S = n/2 × [2a + (n − 1)d] = ${n}/2 × [${2 * a} + ${n - 1} × ${d}] = ${sum}`,
    };
  },
  (v) => {
    const [s, p] = pick(
      [
        [5, 6],
        [7, 12],
        [6, 8],
        [8, 12],
      ] as const,
      v,
    );
    const value = s * s - 2 * p;
    const eq = `x^2 - ${s}x + ${p} = 0`;
    return {
      topic: 'Quadratic Equations',
      stem: {
        en: `If α and β are the roots of the equation ${tex(eq)}, then ${tex('\\alpha^2 + \\beta^2')} equals:`,
        hi: `यदि α और β समीकरण ${tex(eq)} के मूल हैं, तो ${tex('\\alpha^2 + \\beta^2')} का मान है:`,
      },
      answer: value,
      show: plain,
      wrong: [value + 2, value - 4, s * s],
      solution: `α² + β² = (α + β)² − 2αβ = ${s}² − 2 × ${p} = ${value}`,
    };
  },
  (v) => {
    const [n, r] = pick(
      [
        [6, 2],
        [8, 3],
        [10, 2],
        [7, 3],
        [10, 3],
      ] as const,
      v + 1,
    );
    let ways = 1;
    for (let i = 0; i < r; i += 1) ways = (ways * (n - i)) / (i + 1);
    return {
      topic: 'Permutations and Combinations',
      stem: {
        en: `The number of ways of choosing ${r} students out of ${n} students is:`,
        hi: `${n} विद्यार्थियों में से ${r} विद्यार्थियों को चुनने के तरीकों की संख्या है:`,
      },
      answer: ways,
      show: plain,
      wrong: [ways + n, ways * 2, ways - r],
      solution: `${tex(`{}^{${n}}C_{${r}}`)} = ${ways}`,
    };
  },
  (v) => {
    const a = pick([2, 3, 4, 5], v + 2);
    const value = a * a + a;
    const integral = `\\int_0^{${a}} (2x + 1)\\,dx`;
    return {
      topic: 'Definite Integrals',
      stem: {
        en: `The value of ${tex(integral)} is:`,
        hi: `${tex(integral)} का मान है:`,
      },
      answer: value,
      show: plain,
      wrong: [value + 2, value - 3, a * a],
      solution: `∫(2x + 1)dx = x² + x. At the limits 0 to ${a} this is ${a}² + ${a} = ${value}`,
    };
  },
  (v) => {
    const [a, b, c, d] = pick(
      [
        [3, 2, 1, 4],
        [5, 3, 2, 4],
        [4, 1, 2, 3],
        [6, 2, 3, 5],
      ] as const,
      v,
    );
    const det = a * d - b * c;
    const matrix = `\\begin{vmatrix} ${a} & ${b} \\\\ ${c} & ${d} \\end{vmatrix}`;
    return {
      topic: 'Determinants',
      stem: {
        en: `The value of the determinant ${tex(matrix)} is:`,
        hi: `सारणिक ${tex(matrix)} का मान है:`,
      },
      answer: det,
      show: plain,
      wrong: [a * d + b * c, det + 4, det - 3],
      solution: `${a} × ${d} − ${b} × ${c} = ${det}`,
    };
  },
  (v) => {
    const [x1, y1, x2, y2] = pick(
      [
        [0, 0, 3, 4],
        [1, 2, 4, 6],
        [2, 3, 8, 11],
        [-1, -1, 5, 7],
      ] as const,
      v + 3,
    );
    const distance = Math.hypot(x2 - x1, y2 - y1);
    return {
      topic: 'Straight Lines',
      stem: {
        en: `The distance between the points (${num(x1)}, ${num(y1)}) and (${num(x2)}, ${num(y2)}) is:`,
        hi: `बिंदुओं (${num(x1)}, ${num(y1)}) और (${num(x2)}, ${num(y2)}) के बीच की दूरी है:`,
      },
      answer: distance,
      show: unit('units'),
      solution: `d = √[(${num(x2)} − ${num(x1)})² + (${num(y2)} − ${num(y1)})²] = ${num(distance)}`,
    };
  },
  (v) => {
    const k = pick([2, 3, 5, 7], v);
    const limit = `\\lim_{x \\to 0} \\dfrac{\\sin ${k}x}{x}`;
    return {
      topic: 'Limits',
      stem: {
        en: `The value of ${tex(limit)} is:`,
        hi: `${tex(limit)} का मान है:`,
      },
      answer: k,
      show: plain,
      wrong: [1, k + 1, k * k],
      solution: `Write sin(${k}x) / x as ${k} × [sin(${k}x) / (${k}x)]. The bracket tends to 1, so the limit is ${k}.`,
    };
  },
];

export const mathsNumerical: Template[] = [
  (v) => {
    const a = pick([3, 5, 7], v);
    const d = pick([2, 4], v + 1);
    const n = pick([10, 12, 15], v + 2);
    const term = a + (n - 1) * d;
    return {
      topic: 'Sequences and Series',
      stem: {
        en: `The ${n}th term of the arithmetic progression ${a}, ${a + d}, ${a + 2 * d}, … is ______.`,
        hi: `समांतर श्रेणी ${a}, ${a + d}, ${a + 2 * d}, … का ${n}वाँ पद ______ है।`,
      },
      answer: term,
      show: plain,
      solution: `a + (n − 1)d = ${a} + ${n - 1} × ${d} = ${term}`,
    };
  },
  (v) => {
    const c = pick([2, 3], v);
    const k = pick([3, 6], v + 1);
    const slope = 3 * c * c - k;
    return {
      topic: 'Differentiation',
      stem: {
        en: `If ${tex(`f(x) = x^3 - ${k}x`)}, then ${tex(`f'(${c})`)} equals ______.`,
        hi: `यदि ${tex(`f(x) = x^3 - ${k}x`)} है, तो ${tex(`f'(${c})`)} का मान ______ है।`,
      },
      answer: slope,
      show: plain,
      solution: `f′(x) = 3x² − ${k}, so f′(${c}) = 3 × ${c * c} − ${k} = ${slope}`,
    };
  },
  (v) => {
    const [base, value, result] = pick(
      [
        [2, 64, 6],
        [3, 81, 4],
        [5, 125, 3],
        [4, 256, 4],
      ] as const,
      v + 2,
    );
    return {
      topic: 'Logarithms',
      stem: {
        en: `The value of ${tex(`\\log_{${base}} ${value}`)} is ______.`,
        hi: `${tex(`\\log_{${base}} ${value}`)} का मान ______ है।`,
      },
      answer: result,
      show: plain,
      solution: `${value} = ${base}^${result}, so the logarithm is ${result}`,
    };
  },
];
