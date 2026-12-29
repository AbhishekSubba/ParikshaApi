import type { Passage, Question, QuestionOption, QuestionType } from '@/types';
import { html } from './helpers';
import type { Paper } from './paper';

const KEYS = ['A', 'B', 'C', 'D'] as const;

interface Row {
  type: QuestionType;
  stem: string;
  options?: [string, string, string, string];
  /** Keys of the right options, or the right number for a numerical question. */
  answer: string[] | number;
  solution: string;
  passageId?: string;
}

const passage: Passage = {
  id: 'P-BOND-1',
  title: 'VSEPR theory',
  body: html(
    'The VSEPR model predicts the shape of a molecule from the number of electron pairs around the central atom. Pairs repel one another, so they spread out as far apart as they can. A lone pair takes up more room than a bond pair, so the repulsions rank as lone pair–lone pair > lone pair–bond pair > bond pair–bond pair. In xenon tetrafluoride, XeF₄, the central xenon atom has 8 valence electrons. Four of them form bonds with the four fluorine atoms. The other four stay on xenon as two lone pairs.',
  ),
};

const rows: Row[] = [
  { type: 'single', stem: 'Which of the following molecules has a linear shape?', options: ['H₂O', 'BeCl₂', 'NH₃', 'SO₂'], answer: ['B'], solution: 'BeCl₂ has two bond pairs and no lone pair on Be, so it is linear. H₂O and SO₂ are bent and NH₃ is pyramidal.' },
  { type: 'single', stem: 'The hybridisation of each carbon atom in ethyne (C₂H₂) is:', options: ['sp', 'sp²', 'sp³', 'dsp²'], answer: ['A'], solution: 'Each carbon forms two σ bonds (one to H, one to the other C), so it uses two hybrid orbitals: sp.' },
  { type: 'single', stem: 'The bond order of the O₂ molecule is:', options: ['1', '2', '2.5', '3'], answer: ['B'], solution: 'O₂ has 8 bonding and 4 antibonding electrons, so the bond order is (8 − 4) / 2 = 2.' },
  { type: 'single', stem: 'Which of the following molecules is paramagnetic?', options: ['N₂', 'O₂', 'F₂', 'H₂'], answer: ['B'], solution: 'O₂ has two unpaired electrons in its π* orbitals. N₂, F₂ and H₂ have all electrons paired.' },
  { type: 'single', stem: 'The shape of the NH₃ molecule is:', options: ['Trigonal planar', 'Trigonal pyramidal', 'Tetrahedral', 'Bent'], answer: ['B'], solution: 'Nitrogen has three bond pairs and one lone pair. The lone pair pushes the bonds into a pyramid.' },
  { type: 'single', stem: 'Which of the following molecules has the largest bond angle?', options: ['H₂O', 'NH₃', 'CH₄', 'BF₃'], answer: ['D'], solution: 'The angles are H₂O 104.5°, NH₃ 107°, CH₄ 109.5° and BF₃ 120°.' },
  { type: 'single', stem: 'Which of the following has the highest lattice energy?', options: ['NaCl', 'KCl', 'MgO', 'CsI'], answer: ['C'], solution: 'MgO has doubly charged ions that are also small, so its ions attract each other the most.' },
  { type: 'single', stem: 'Which of the following shows the strongest hydrogen bonding?', options: ['HCl', 'H₂S', 'HF', 'HBr'], answer: ['C'], solution: 'Fluorine is the most electronegative and the smallest, so the H–F···H bond is the strongest.' },
  { type: 'single', stem: 'Which of the following molecules has zero dipole moment?', options: ['H₂O', 'NH₃', 'CO₂', 'HCl'], answer: ['C'], solution: 'CO₂ is linear, so the two C=O dipoles point in opposite directions and cancel.' },
  { type: 'single', stem: 'According to VSEPR theory, the shape of SF₄ is:', options: ['Tetrahedral', 'Square planar', 'See-saw', 'Trigonal pyramidal'], answer: ['C'], solution: 'Sulphur has four bond pairs and one lone pair, five pairs in all. The lone pair sits in the equatorial position, which gives a see-saw.' },
  { type: 'single', stem: 'Which of the following species has the shortest bond length?', options: ['O₂⁺', 'O₂', 'O₂⁻', 'O₂²⁻'], answer: ['A'], solution: 'The bond orders are O₂⁺ 2.5, O₂ 2, O₂⁻ 1.5 and O₂²⁻ 1. The higher the bond order, the shorter the bond.' },
  { type: 'single', stem: 'Which of the following is an electron-deficient molecule?', options: ['NH₃', 'BF₃', 'H₂O', 'CH₄'], answer: ['B'], solution: 'Boron in BF₃ has only 6 electrons in its outer shell, two short of an octet.' },
  { type: 'single', stem: 'The hybridisation of sulphur in SF₆ is:', options: ['sp³d', 'sp³d²', 'sp³', 'dsp²'], answer: ['B'], solution: 'Six bond pairs and no lone pair need six hybrid orbitals: one s, three p and two d.' },
  { type: 'single', stem: 'Which of the following contains a coordinate (dative) bond?', options: ['CH₄', 'NaCl', 'NH₄⁺', 'H₂'], answer: ['C'], solution: 'In NH₄⁺ the lone pair of NH₃ is donated to H⁺, which forms a coordinate bond.' },
  { type: 'single', stem: 'Which of the following pairs of species is isostructural?', options: ['BF₃ and NH₃', 'CO₂ and SO₂', 'CO₃²⁻ and NO₃⁻', 'H₂O and BeCl₂'], answer: ['C'], solution: 'Both CO₃²⁻ and NO₃⁻ have three bond pairs and no lone pair on the central atom, so both are trigonal planar.' },
  { type: 'single', stem: 'Which of the following is a covalent network solid?', options: ['NaCl', 'Diamond', 'Dry ice', 'Ice'], answer: ['B'], solution: 'Every carbon atom in diamond is covalently bonded to four others in one giant lattice. Dry ice and ice are molecular solids.' },
  { type: 'single', stem: 'The H–O–H angle in water (104.5°) is smaller than the H–N–H angle in ammonia (107°) mainly because:', options: ['Oxygen has two lone pairs, which repel the bond pairs more strongly', 'Oxygen is less electronegative than nitrogen', 'Water has no lone pairs', 'Water forms no hydrogen bonds'], answer: ['A'], solution: 'Two lone pairs on oxygen squeeze the bond pairs closer than the single lone pair on nitrogen does.' },

  { type: 'passage', passageId: passage.id, stem: 'The shape of XeF₄ is:', options: ['Tetrahedral', 'Square planar', 'See-saw', 'Octahedral'], answer: ['B'], solution: 'Four bond pairs and two lone pairs make an octahedral arrangement. The two lone pairs sit opposite each other, so the four fluorine atoms lie in one plane.' },
  { type: 'passage', passageId: passage.id, stem: 'The number of lone pairs on the central atom of XeF₄ is:', options: ['0', '1', '2', '3'], answer: ['C'], solution: 'The passage says four of the eight valence electrons stay on xenon. Four electrons make two lone pairs.' },
  { type: 'passage', passageId: passage.id, stem: 'Which repulsion is the strongest?', options: ['Bond pair–bond pair', 'Lone pair–bond pair', 'Lone pair–lone pair', 'All are equal'], answer: ['C'], solution: 'The passage ranks lone pair–lone pair repulsion highest.' },

  { type: 'multiple', stem: 'Which of the following molecules are non-polar? Select all that apply.', options: ['CO₂', 'H₂O', 'BF₃', 'CCl₄'], answer: ['A', 'C', 'D'], solution: 'CO₂, BF₃ and CCl₄ are symmetrical, so their bond dipoles cancel. H₂O is bent and polar.' },
  { type: 'multiple', stem: 'Which of the following species are paramagnetic? Select all that apply.', options: ['O₂', 'N₂', 'NO', 'C₂'], answer: ['A', 'C'], solution: 'O₂ has two unpaired electrons and NO has one. N₂ and C₂ have all electrons paired.' },
  { type: 'multiple', stem: 'Which of the following have a tetrahedral shape? Select all that apply.', options: ['NH₄⁺', 'CH₄', 'XeF₄', 'SO₄²⁻'], answer: ['A', 'B', 'D'], solution: 'NH₄⁺, CH₄ and SO₄²⁻ each have four bond pairs and no lone pair. XeF₄ is square planar.' },
  { type: 'multiple', stem: 'In which of the following is the central atom sp² hybridised? Select all that apply.', options: ['BF₃', 'NH₃', 'SO₂', 'CO₃²⁻'], answer: ['A', 'C', 'D'], solution: 'BF₃, SO₂ and CO₃²⁻ each have three electron pairs around the central atom. NH₃ has four, so it is sp³.' },

  { type: 'numerical', stem: 'The bond order of the N₂ molecule is ______.', answer: 3, solution: 'N₂ has 10 bonding and 4 antibonding electrons, so the bond order is (10 − 4) / 2 = 3.' },
  { type: 'numerical', stem: 'The number of sigma (σ) bonds in propene, CH₃–CH=CH₂, is ______.', answer: 8, solution: 'There are 6 C–H bonds and 2 C–C σ bonds. The C=C double bond adds one π bond but no extra σ bond.' },
  { type: 'numerical', stem: 'The number of lone pairs on the central atom of XeF₂ is ______.', answer: 3, solution: 'Xenon has 8 valence electrons and uses 2 for the two bonds. The remaining 6 form three lone pairs.' },
  { type: 'numerical', stem: 'The number of pi (π) bonds in benzoic acid, C₆H₅COOH, is ______.', answer: 4, solution: 'The benzene ring has 3 π bonds and the C=O group has 1.' },
  { type: 'numerical', stem: 'The bond order of the O₂⁺ ion is ______.', answer: 2.5, solution: 'O₂⁺ has 8 bonding and 3 antibonding electrons, so the bond order is (8 − 3) / 2 = 2.5.' },
  { type: 'numerical', stem: 'Among CO₂, BF₃, H₂O, CCl₄, NH₃ and SF₆, the number of molecules with zero dipole moment is ______.', answer: 4, solution: 'CO₂, BF₃, CCl₄ and SF₆ are symmetrical, so their dipoles cancel.' },
];

function toQuestion(row: Row, index: number): Question {
  const id = `CH05-${String(index + 1).padStart(2, '0')}`;
  const options: QuestionOption[] = (row.options ?? []).map((text, optionIndex) => ({ key: KEYS[optionIndex] ?? 'A', text: html(text) }));
  const base = {
    id,
    exam: 'jee' as const,
    subject: 'Chemistry',
    topic: 'Chemical Bonding',
    difficulty: 'medium' as const,
    stem: html(row.stem),
    options,
    solution: html(row.solution),
    status: 'published' as const,
    usedInTests: 1,
    updatedAt: '2026-11-18',
    createdBy: 'Rajesh Kulkarni',
    passageId: row.passageId,
  };

  if (row.type === 'numerical' && typeof row.answer === 'number') {
    return { ...base, type: 'numerical', correctKeys: [], numericAnswer: { value: row.answer, tolerance: 0 }, marking: { correct: 4, wrong: 0 } };
  }
  const keys = Array.isArray(row.answer) ? row.answer : [];
  if (row.type === 'multiple') {
    return { ...base, type: 'multiple', correctKeys: keys, marking: { correct: 4, wrong: -2 } };
  }
  return { ...base, type: row.type, correctKeys: keys, marking: { correct: 4, wrong: -1 } };
}

/** Chapter test 05, Chemical Bonding: 30 questions written by hand, 120 marks, English only. */
export function buildBondingPaper(testId: string): Paper {
  const questions = rows.map(toQuestion);
  return {
    testId,
    sections: [
      { id: 'section-a', name: 'Section A', questionIds: questions.slice(0, 24).map((question) => question.id) },
      { id: 'section-b', name: 'Section B', questionIds: questions.slice(24).map((question) => question.id) },
    ],
    questions,
    passages: [passage],
    marking: [
      { type: 'single', correct: 4, wrong: -1 },
      { type: 'multiple', correct: 4, wrong: -2, partialPerOption: 1 },
      { type: 'numerical', correct: 4, wrong: 0 },
      { type: 'passage', correct: 4, wrong: -1 },
    ],
    languages: ['en'],
  };
}
