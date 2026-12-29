import { ApiError } from '@/api/errors';
import { toCsv } from '@/lib/csv';
import { isGmail } from '@/lib/gmail';
import type {
  AddStudentRequest,
  AddStudentsToBatchRequest,
  AddStudentsToBatchResult,
  Batch,
  BatchDetail,
  BatchList,
  BatchStudent,
  CreateBatchRequest,
  ExamFamily,
  Id,
  IsoDate,
  Student,
  StudentPage,
  StudentQuery,
  StudentStatus,
} from '@/types';
import { istAt } from '../dates';
import { mix, pick } from '../papers/helpers';
import { daysFromToday, todayIst } from './dates';
import { findAdminSeries } from './seriesStore';
import { overlay, persist } from './store';

// ------------------------------------------------------------------ Batches

interface BatchSeed extends Omit<Batch, 'seatsFilled'> {
  /** Students in the batch when the demo starts. */
  filled: number;
  city: string;
  series: { id: Id; name: string }[];
}

const jeeMain = { id: 'ser-jee-main-2027', name: 'JEE Main 2027 Test Series' };
const jeeAdvanced = { id: 'ser-jee-advanced-2027', name: 'JEE Advanced 2027 Test Series' };
const neet = { id: 'ser-neet-ug-2027', name: 'NEET UG 2027 Test Series' };
const upsc = { id: 'ser-upsc-prelims-2027', name: 'UPSC Prelims 2027 Test Series' };
const ssc = { id: 'ser-ssc-cgl-tier-1', name: 'SSC CGL Tier 1 Test Series' };
const bank = { id: 'ser-bank-po-clerk', name: 'Bank PO and Clerk Test Series' };
const chemistry = { id: 'ser-chem-chapter-tests', name: 'Chemistry Chapter Tests' };

/** The six running batches on the design board. 412 students in all. */
const batchSeeds: BatchSeed[] = [
  {
    id: 'bat-jee-pune-am',
    name: 'JEE 2027 · Pune morning',
    exam: 'jee',
    schedule: 'Mon to Sat, 7:00 am to 1:00 pm',
    teacherName: 'Rajesh Kulkarni',
    seats: 80,
    filled: 62,
    feePerStudent: 110000,
    startsOn: '2026-06-01',
    avgAttendance: 88,
    avgPercentile: 86.4,
    city: 'Pune',
    series: [jeeMain, chemistry],
  },
  {
    id: 'bat-jee-delhi-pm',
    name: 'JEE 2027 · Delhi evening',
    exam: 'jee',
    schedule: 'Mon to Fri, 4:00 pm to 9:00 pm',
    teacherName: 'Anita Choudhury',
    seats: 80,
    filled: 71,
    feePerStudent: 105000,
    startsOn: '2026-06-15',
    avgAttendance: 84,
    avgPercentile: 83.1,
    city: 'Delhi',
    series: [jeeMain, jeeAdvanced],
  },
  {
    id: 'bat-neet-hyd',
    name: 'NEET 2027 · Hyderabad',
    exam: 'neet',
    schedule: 'Mon to Sat, 8:00 am to 2:00 pm',
    teacherName: 'Dr. Suresh Rao',
    seats: 60,
    filled: 58,
    feePerStudent: 125000,
    startsOn: '2026-06-01',
    avgAttendance: 91,
    avgPercentile: 88.2,
    city: 'Hyderabad',
    series: [neet],
  },
  {
    id: 'bat-neet-ahd',
    name: 'NEET 2027 · Ahmedabad',
    exam: 'neet',
    schedule: 'Mon to Sat, 7:30 am to 1:30 pm',
    teacherName: 'Dr. Meenal Shah',
    seats: 60,
    filled: 49,
    feePerStudent: 120000,
    startsOn: '2026-06-08',
    avgAttendance: 86,
    avgPercentile: 85.7,
    city: 'Ahmedabad',
    series: [neet],
  },
  {
    id: 'bat-upsc-delhi',
    name: 'UPSC 2027 · Delhi',
    exam: 'upsc',
    schedule: 'Mon to Fri, 10:00 am to 3:00 pm',
    teacherName: 'Vikram Bhatt',
    seats: 50,
    filled: 38,
    feePerStudent: 140000,
    startsOn: '2026-07-01',
    avgAttendance: 82,
    avgPercentile: 78.9,
    city: 'Delhi',
    series: [upsc],
  },
  {
    id: 'bat-ssc-lucknow',
    name: 'SSC CGL · Lucknow',
    exam: 'ssc',
    schedule: 'Mon to Sat, 5:00 pm to 8:00 pm',
    teacherName: 'Imran Qureshi',
    seats: 150,
    filled: 134,
    feePerStudent: 38000,
    startsOn: '2026-07-13',
    avgAttendance: 79,
    avgPercentile: 76.5,
    city: 'Lucknow',
    series: [ssc],
  },
];

function batchRecords(): BatchSeed[] {
  const created = overlay().batches.created.map<BatchSeed>((batch) => ({
    ...batch,
    filled: 0,
    city: '',
    series: overlay().batches.seriesOf[batch.id] ?? [],
  }));
  return [...created, ...batchSeeds];
}

// ------------------------------------------------------------------ Students

const TOTAL_STUDENTS = 8420;
const ACTIVE_LAST_7_DAYS = 6912;
const INVITED = 295;
const INACTIVE = 547;
const LAPSING = 666;

const surnamesByRegion: Record<string, string[]> = {
  pune: ['Kulkarni', 'Jadhav', 'Patil', 'Deshmukh', 'Pawar', 'Joshi', 'Shinde', 'More', 'Gaikwad', 'Bhosale', 'Kale', 'Chavan', 'Phadke', 'Apte'],
  north: ['Malhotra', 'Gupta', 'Sharma', 'Verma', 'Arora', 'Chopra', 'Kapoor', 'Bansal', 'Mehra', 'Saxena', 'Singh', 'Khanna', 'Sethi', 'Bhatia'],
  south: ['Reddy', 'Rao', 'Naidu', 'Goud', 'Varma', 'Raju', 'Iyer', 'Nair', 'Menon', 'Pillai', 'Krishnan', 'Subramanian', 'Hegde', 'Shetty'],
  west: ['Patel', 'Shah', 'Desai', 'Mehta', 'Trivedi', 'Parekh', 'Thakkar', 'Modi', 'Doshi', 'Bhatt', 'Joshi', 'Vyas'],
  east: ['Das', 'Banerjee', 'Chatterjee', 'Mukherjee', 'Ghosh', 'Sen', 'Bose', 'Roy', 'Mishra', 'Sahoo', 'Behera', 'Choudhury'],
  hindi: ['Ansari', 'Yadav', 'Mishra', 'Tiwari', 'Srivastava', 'Pandey', 'Siddiqui', 'Khan', 'Dubey', 'Shukla', 'Chauhan', 'Rathore', 'Qureshi', 'Kumar'],
};

const firstNames = [
  'Aarav', 'Vivaan', 'Aditya', 'Arjun', 'Reyansh', 'Krishna', 'Ishaan', 'Shaurya', 'Atharv', 'Rohan', 'Siddharth', 'Karan', 'Varun', 'Nikhil', 'Pranav', 'Yash', 'Harsh', 'Dev',
  'Tushar', 'Saurabh', 'Gaurav', 'Abhishek', 'Ankit', 'Mohammed', 'Imran', 'Faisal', 'Zaid', 'Irfan', 'Aman', 'Dhruv', 'Lakshya', 'Tanmay', 'Sahil', 'Rishi', 'Vedant', 'Mayank',
  'Ananya', 'Aadhya', 'Saanvi', 'Ira', 'Myra', 'Riya', 'Kavya', 'Meera', 'Neha', 'Priya', 'Shruti', 'Anjali', 'Divya', 'Nandini', 'Sakshi', 'Isha', 'Aisha', 'Fatima', 'Simran',
  'Harleen', 'Jhanvi', 'Pallavi', 'Swati', 'Bhavna', 'Mahima', 'Khushi', 'Aarohi', 'Trisha', 'Lavanya', 'Gayatri', 'Sanya', 'Mansi', 'Payal', 'Komal', 'Aditi',
];

const otherCities: { city: string; region: keyof typeof surnamesByRegion }[] = [
  { city: 'Mumbai', region: 'west' },
  { city: 'Pune', region: 'pune' },
  { city: 'Delhi', region: 'north' },
  { city: 'Bengaluru', region: 'south' },
  { city: 'Hyderabad', region: 'south' },
  { city: 'Chennai', region: 'south' },
  { city: 'Kolkata', region: 'east' },
  { city: 'Ahmedabad', region: 'west' },
  { city: 'Jaipur', region: 'north' },
  { city: 'Lucknow', region: 'hindi' },
  { city: 'Indore', region: 'hindi' },
  { city: 'Nagpur', region: 'pune' },
  { city: 'Patna', region: 'hindi' },
  { city: 'Bhopal', region: 'hindi' },
  { city: 'Surat', region: 'west' },
  { city: 'Kochi', region: 'south' },
  { city: 'Chandigarh', region: 'north' },
  { city: 'Nashik', region: 'pune' },
  { city: 'Ranchi', region: 'east' },
  { city: 'Coimbatore', region: 'south' },
  { city: 'Vadodara', region: 'west' },
  { city: 'Guwahati', region: 'east' },
  { city: 'Bhubaneswar', region: 'east' },
  { city: 'Dehradun', region: 'north' },
];

const regionOfBatchCity: Record<string, keyof typeof surnamesByRegion> = {
  Pune: 'pune',
  Delhi: 'north',
  Hyderabad: 'south',
  Ahmedabad: 'west',
  Lucknow: 'hindi',
};

const examWeights: ExamFamily[] = [
  ...Array<ExamFamily>(38).fill('jee'),
  ...Array<ExamFamily>(30).fill('neet'),
  ...Array<ExamFamily>(8).fill('upsc'),
  ...Array<ExamFamily>(14).fill('ssc'),
  ...Array<ExamFamily>(10).fill('banking'),
];

const seriesByExam: Record<ExamFamily, string> = {
  jee: jeeMain.name,
  neet: neet.name,
  upsc: upsc.name,
  ssc: ssc.name,
  banking: bank.name,
};

type Category = 'invited' | 'inactive' | 'lapsing' | 'recent';

/** A repeatable shuffle, so the same students are in the same batches every time. */
function shuffled<T>(items: T[], seed: number): T[] {
  const list = [...items];
  let state = seed % 2147483647 || 1;
  const next = (): number => {
    state = (state * 16807) % 2147483647;
    return state / 2147483647;
  };
  for (let i = list.length - 1; i > 0; i -= 1) {
    const j = Math.floor(next() * (i + 1));
    const a = list[i];
    const b = list[j];
    if (a !== undefined && b !== undefined) {
      list[i] = b;
      list[j] = a;
    }
  }
  return list;
}

const pad3 = (n: number): string => String(n).padStart(3, '0');

interface Explicit {
  name: string;
  email: string;
  batchId: Id | null;
  city: string;
  seriesNames: string[];
  testsTaken: number;
  avgPercentile: number | null;
  lastActiveAt: string | null;
  status: StudentStatus;
  joinedOn: IsoDate | null;
}

const explicit: Explicit[] = [
  { name: 'Aarav Sharma', email: 'aarav.sharma27@gmail.com', batchId: 'bat-jee-pune-am', city: 'Pune', seriesNames: [jeeMain.name, chemistry.name], testsTaken: 7, avgPercentile: 91.2, lastActiveAt: istAt(0, 9, 14), status: 'active', joinedOn: '2026-06-01' },
  { name: 'Diya Patel', email: 'diya.patel.neet@gmail.com', batchId: 'bat-neet-ahd', city: 'Ahmedabad', seriesNames: [neet.name], testsTaken: 12, avgPercentile: 88.6, lastActiveAt: istAt(0, 8, 2), status: 'active', joinedOn: '2026-06-08' },
  { name: 'Kabir Malhotra', email: 'kabir.malhotra05@gmail.com', batchId: 'bat-jee-delhi-pm', city: 'Delhi', seriesNames: [jeeMain.name, jeeAdvanced.name], testsTaken: 9, avgPercentile: 84.1, lastActiveAt: istAt(-1, 19, 20), status: 'active', joinedOn: '2026-06-15' },
  { name: 'Sneha Reddy', email: 'sneha.reddy.hyd@gmail.com', batchId: 'bat-neet-hyd', city: 'Hyderabad', seriesNames: [neet.name], testsTaken: 15, avgPercentile: 95.3, lastActiveAt: istAt(0, 7, 40), status: 'active', joinedOn: '2026-06-01' },
  { name: 'Mohammed Faizan', email: 'faizan.ansari11@gmail.com', batchId: 'bat-ssc-lucknow', city: 'Lucknow', seriesNames: [ssc.name], testsTaken: 21, avgPercentile: 79.8, lastActiveAt: istAt(-4, 21, 5), status: 'active', joinedOn: '2026-07-13' },
  { name: 'Pooja Yadav', email: 'pooja.yadav.upsc@gmail.com', batchId: 'bat-upsc-delhi', city: 'Delhi', seriesNames: [upsc.name], testsTaken: 6, avgPercentile: 72.5, lastActiveAt: istAt(-2, 18, 30), status: 'active', joinedOn: '2026-07-01' },
  { name: 'Rahul Verma', email: 'rahul.verma.bank@gmail.com', batchId: null, city: 'Patna', seriesNames: [bank.name], testsTaken: 0, avgPercentile: null, lastActiveAt: null, status: 'invited', joinedOn: null },
  { name: 'Tanvi Kulkarni', email: 'tanvi.kulkarni22@gmail.com', batchId: 'bat-jee-pune-am', city: 'Pune', seriesNames: [jeeMain.name], testsTaken: 4, avgPercentile: 66.0, lastActiveAt: istAt(-40, 10, 0), status: 'inactive', joinedOn: '2026-06-01' },
  { name: 'Omkar Jadhav', email: 'omkar.jadhav.jee@gmail.com', batchId: 'bat-jee-pune-am', city: 'Pune', seriesNames: [jeeMain.name], testsTaken: 6, avgPercentile: 82.7, lastActiveAt: istAt(-1, 20, 45), status: 'active', joinedOn: '2026-06-14' },
  { name: 'Ritika Menon', email: 'ritika.menon.jee@gmail.com', batchId: 'bat-jee-pune-am', city: 'Pune', seriesNames: [jeeMain.name, jeeAdvanced.name], testsTaken: 5, avgPercentile: 89.4, lastActiveAt: istAt(-3, 17, 10), status: 'active', joinedOn: '2026-07-03' },
];

function batchNameOf(id: Id | null): string | null {
  if (!id) return null;
  return batchRecords().find((batch) => batch.id === id)?.name ?? null;
}

interface BaseData {
  students: Student[];
  joinedOn: Map<Id, IsoDate>;
}

let base: BaseData | undefined;

function buildBase(): BaseData {
  const students: Student[] = [];
  const joinedOn = new Map<Id, IsoDate>();
  const usedEmails = new Set<string>();
  const usedNames = new Set<string>(explicit.map((item) => item.name));

  explicit.forEach((item, index) => {
    const id = `stu-${pad3(index + 1)}`;
    usedEmails.add(item.email);
    const phone = `9${String(100000000 + (mix(index, 31) % 800000000))}`;
    students.push({
      id,
      name: item.name,
      email: item.email,
      phone,
      city: item.city,
      batchId: item.batchId,
      batchName: item.batchId ? (batchSeeds.find((batch) => batch.id === item.batchId)?.name ?? null) : null,
      seriesNames: item.seriesNames,
      testsTaken: item.testsTaken,
      avgPercentile: item.avgPercentile,
      lastActiveAt: item.lastActiveAt,
      status: item.status,
    });
    if (item.joinedOn) joinedOn.set(id, item.joinedOn);
  });

  // Exact counts, shuffled, so the totals on the design board hold and the mix still looks natural.
  const generatedCount = TOTAL_STUDENTS - explicit.length;
  const recentCount = ACTIVE_LAST_7_DAYS - explicit.filter((item) => item.status === 'active' && item.lastActiveAt !== null && daysSince(item.lastActiveAt) < 7).length;
  const invitedCount = INVITED - 1;
  const inactiveCount = INACTIVE - 1;
  const lapsingCount = generatedCount - recentCount - invitedCount - inactiveCount;
  if (lapsingCount !== LAPSING) throw new Error(`Student counts do not add up: ${lapsingCount}`);
  const categories = shuffled<Category>(
    [
      ...Array<Category>(recentCount).fill('recent'),
      ...Array<Category>(invitedCount).fill('invited'),
      ...Array<Category>(inactiveCount).fill('inactive'),
      ...Array<Category>(lapsingCount).fill('lapsing'),
    ],
    4242,
  );

  // Fill the rest of each batch from active students, a slice at a time.
  const candidates = shuffled(
    categories.map((category, index) => ({ category, index })).filter((entry) => entry.category === 'recent' || entry.category === 'lapsing'),
    977,
  );
  const batchOfIndex = new Map<number, BatchSeed>();
  let cursor = 0;
  for (const batch of batchSeeds) {
    const alreadyIn = explicit.filter((item) => item.batchId === batch.id).length;
    for (let n = 0; n < batch.filled - alreadyIn; n += 1) {
      const entry = candidates[cursor];
      cursor += 1;
      if (entry) batchOfIndex.set(entry.index, batch);
    }
  }

  categories.forEach((category, offset) => {
    const index = explicit.length + offset;
    const batch = batchOfIndex.get(offset);
    const city = batch ? batch.city : pick(otherCities, mix(index, 3)).city;
    const region = batch ? (regionOfBatchCity[batch.city] ?? 'north') : (otherCities.find((entry) => entry.city === city)?.region ?? 'north');
    const surnames = surnamesByRegion[region] ?? surnamesByRegion.north ?? ['Kumar'];
    let first = pick(firstNames, mix(index, 5));
    let last = pick(surnames, mix(index, 7));
    let name = `${first} ${last}`;
    // Two people with the same name are fine, but the demo should not repeat a name from the design board.
    for (let attempt = 1; usedNames.has(name) && explicit.some((item) => item.name === name); attempt += 1) {
      first = pick(firstNames, mix(index, 5) + attempt);
      name = `${first} ${last}`;
    }
    usedNames.add(name);

    const exam = batch ? batch.exam : pick(examWeights, mix(index, 11));
    const seriesNames = [seriesByExam[exam]];
    if (exam === 'jee' && mix(index, 13) % 100 < 35) seriesNames.push(jeeAdvanced.name);

    let email = `${first}.${last}${10 + (mix(index, 17) % 89)}@gmail.com`.toLowerCase();
    if (usedEmails.has(email)) email = `${first}.${last}.${index}@gmail.com`.toLowerCase();
    usedEmails.add(email);

    let status: StudentStatus = 'active';
    let testsTaken = 0;
    let lastActiveAt: string | null = null;
    if (category === 'recent') {
      testsTaken = 2 + (mix(index, 19) % 24);
      lastActiveAt = istAt(-(mix(index, 23) % 7), 6 + (mix(index, 29) % 16), mix(index, 37) % 60);
    } else if (category === 'lapsing') {
      testsTaken = 3 + (mix(index, 19) % 12);
      lastActiveAt = istAt(-(8 + (mix(index, 23) % 22)), 7 + (mix(index, 29) % 14), mix(index, 37) % 60);
    } else if (category === 'inactive') {
      status = 'inactive';
      testsTaken = 1 + (mix(index, 19) % 6);
      lastActiveAt = istAt(-(31 + (mix(index, 23) % 90)), 9 + (mix(index, 29) % 10), mix(index, 37) % 60);
    } else {
      status = 'invited';
    }

    const id = `stu-${pad3(index + 1)}`;
    students.push({
      id,
      name,
      email,
      phone: `${pick(['98', '97', '96', '99', '88', '70', '63', '79'], mix(index, 41))}${String(10000000 + (mix(index, 43) % 90000000))}`,
      city,
      batchId: batch?.id ?? null,
      batchName: batch?.name ?? null,
      seriesNames,
      testsTaken,
      avgPercentile: testsTaken === 0 ? null : Math.round((42 + (mix(index, 47) % 570) / 10) * 10) / 10,
      lastActiveAt,
      status,
    });
    if (batch) {
      // People join in the weeks before and just after the batch starts, and never in the future.
      const startsOn = new Date(`${batch.startsOn}T00:00:00Z`).getTime();
      const joined = new Date(startsOn + ((mix(index, 53) % 22) - 10) * 86_400_000).toISOString().slice(0, 10);
      joinedOn.set(id, joined > todayIst() ? todayIst() : joined);
    }
  });

  return { students, joinedOn };
}

function baseData(): BaseData {
  base ??= buildBase();
  return base;
}

function daysSince(iso: string): number {
  return (Date.now() - new Date(iso).getTime()) / 86_400_000;
}

/** Every student, with batch changes made in this browser. Students added here come first. */
export function allStudents(): Student[] {
  const { created, batchOf } = overlay().students;
  const list = [...created, ...baseData().students];
  if (Object.keys(batchOf).length === 0) return list;
  return list.map((student) => {
    if (!(student.id in batchOf)) return student;
    const batchId = batchOf[student.id] ?? null;
    return { ...student, batchId, batchName: batchNameOf(batchId) };
  });
}

function joinedOnOf(studentId: Id): IsoDate | undefined {
  return overlay().students.joinedOn[studentId] ?? baseData().joinedOn.get(studentId);
}

const sorters: Record<string, (a: Student, b: Student) => number> = {
  name: (a, b) => a.name.localeCompare(b.name),
  testsTaken: (a, b) => a.testsTaken - b.testsTaken,
  avgPercentile: (a, b) => (a.avgPercentile ?? -1) - (b.avgPercentile ?? -1),
  lastActiveAt: (a, b) => (a.lastActiveAt ? new Date(a.lastActiveAt).getTime() : 0) - (b.lastActiveAt ? new Date(b.lastActiveAt).getTime() : 0),
};

function filtered(query: StudentQuery): Student[] {
  const needle = (query.search ?? '').trim().toLowerCase();
  const seriesName = query.seriesId ? findAdminSeries(query.seriesId)?.name : undefined;
  let found = allStudents().filter((student) => {
    if (query.batchId && student.batchId !== query.batchId) return false;
    if (query.city && student.city !== query.city) return false;
    if (query.status && student.status !== query.status) return false;
    if (query.seriesId && (!seriesName || !student.seriesNames.includes(seriesName))) return false;
    if (needle.length === 0) return true;
    return student.name.toLowerCase().includes(needle) || student.email.toLowerCase().includes(needle) || student.phone.includes(needle);
  });
  const sorter = query.sort ? sorters[query.sort] : undefined;
  if (sorter) {
    found = [...found].sort(sorter);
    if (query.order === 'desc') found.reverse();
  }
  return found;
}

export function listStudents(query: StudentQuery): StudentPage {
  const everyone = allStudents();
  const found = filtered(query);
  const pageSize = query.pageSize ?? 10;
  const page = Math.max(1, query.page ?? 1);
  const cutoff = Date.now() - 7 * 86_400_000;
  return {
    items: found.slice((page - 1) * pageSize, page * pageSize),
    total: found.length,
    page,
    pageSize,
    totals: {
      students: everyone.length,
      activeLast7Days: everyone.filter((student) => student.lastActiveAt !== null && new Date(student.lastActiveAt).getTime() >= cutoff).length,
    },
    cities: [...new Set(everyone.map((student) => student.city))].sort((a, b) => a.localeCompare(b)),
  };
}

/** The students matching a filter, as CSV text. Every page, not only the one on screen. */
export function exportStudentsCsv(query: StudentQuery): string {
  const header = ['Name', 'Email', 'Phone', 'City', 'Batch', 'Series', 'Tests taken', 'Average percentile', 'Last active', 'Status'];
  const lines = filtered(query).map((student) => [
    student.name,
    student.email,
    student.phone,
    student.city,
    student.batchName,
    student.seriesNames.join('; '),
    student.testsTaken,
    student.avgPercentile,
    student.lastActiveAt ? student.lastActiveAt.slice(0, 10) : null,
    student.status,
  ]);
  return toCsv([header, ...lines]);
}

function invalid(details: Record<string, string[]>): ApiError {
  return new ApiError(422, { code: 'VALIDATION_FAILED', message: 'Some fields need your attention.', details });
}

export function emailTaken(email: string): boolean {
  const wanted = email.trim().toLowerCase();
  return allStudents().some((student) => student.email.toLowerCase() === wanted);
}

export function addStudent(request: AddStudentRequest): Student {
  const details: Record<string, string[]> = {};
  if (request.name.trim().length < 2) details.name = ['Enter the student’s full name.'];
  if (!isGmail(request.email)) {
    details.email = ['Enter the Gmail address the student will sign in with, for example name@gmail.com.'];
  } else if (emailTaken(request.email)) {
    details.email = ['A student with this email is already on the list.'];
  }
  if (request.phone && !/^[6-9]\d{9}$/.test(request.phone.trim())) details.phone = ['Enter a 10-digit mobile number.'];
  const batch = request.batchId ? batchRecords().find((item) => item.id === request.batchId) : undefined;
  if (request.batchId && !batch) details.batchId = ['This batch no longer exists.'];
  if (Object.keys(details).length > 0) throw invalid(details);

  if (batch && countIn(batch.id) >= batch.seats) {
    throw new ApiError(409, { code: 'BATCH_FULL', message: `${batch.name} has no seats left. Choose another batch or increase its seats.` });
  }

  const id = `stu-${String(TOTAL_STUDENTS + overlay().students.created.length + 1)}`;
  const student: Student = {
    id,
    name: request.name.trim(),
    email: request.email.trim().toLowerCase(),
    phone: request.phone?.trim() ?? '',
    city: request.city?.trim() || batch?.city || '',
    batchId: batch?.id ?? null,
    batchName: batch?.name ?? null,
    seriesNames: request.seriesIds.map((seriesId) => findAdminSeries(seriesId)?.name).filter((name): name is string => name !== undefined),
    testsTaken: 0,
    avgPercentile: null,
    lastActiveAt: null,
    status: 'invited',
  };
  overlay().students.created = [student, ...overlay().students.created];
  overlay().students.joinedOn[id] = daysFromToday(0);
  persist();
  return student;
}

/** For the Excel import: adds students that passed validation. Returns how many were new. */
export function addImportedStudents(rows: { name: string; email: string; phone?: string; city?: string; batchId: Id | null }[]): number {
  let added = 0;
  for (const row of rows) {
    if (emailTaken(row.email)) continue;
    const batch = row.batchId ? batchRecords().find((item) => item.id === row.batchId) : undefined;
    const id = `stu-${String(TOTAL_STUDENTS + overlay().students.created.length + 1)}`;
    overlay().students.created = [
      {
        id,
        name: row.name.trim(),
        email: row.email.trim().toLowerCase(),
        phone: row.phone?.trim() ?? '',
        city: row.city?.trim() || batch?.city || '',
        batchId: batch?.id ?? null,
        batchName: batch?.name ?? null,
        seriesNames: [],
        testsTaken: 0,
        avgPercentile: null,
        lastActiveAt: null,
        status: 'invited',
      },
      ...overlay().students.created,
    ];
    overlay().students.joinedOn[id] = daysFromToday(0);
    added += 1;
  }
  persist();
  return added;
}

// ------------------------------------------------------------------ Batches, read and write

function countIn(batchId: Id): number {
  return allStudents().reduce((sum, student) => (student.batchId === batchId ? sum + 1 : sum), 0);
}

function withCounts(): Batch[] {
  const counts = new Map<Id, number>();
  for (const student of allStudents()) {
    if (student.batchId) counts.set(student.batchId, (counts.get(student.batchId) ?? 0) + 1);
  }
  return batchRecords().map(({ filled: _filled, city: _city, series: _series, ...batch }) => ({ ...batch, seatsFilled: counts.get(batch.id) ?? 0 }));
}

export function listBatches(): BatchList {
  const items = withCounts();
  return { items, totalStudents: items.reduce((sum, batch) => sum + batch.seatsFilled, 0) };
}

export function getBatch(id: Id): BatchDetail {
  const batch = withCounts().find((item) => item.id === id);
  if (!batch) {
    throw new ApiError(404, { code: 'BATCH_NOT_FOUND', message: 'We could not find this batch. It may have been closed.' });
  }
  const record = batchRecords().find((item) => item.id === id);
  const members: BatchStudent[] = allStudents()
    .filter((student) => student.batchId === id)
    .map((student) => ({ id: student.id, name: student.name, joinedOn: joinedOnOf(student.id) ?? batch.startsOn }))
    .sort((a, b) => b.joinedOn.localeCompare(a.joinedOn) || a.id.localeCompare(b.id))
    .slice(0, 4);
  return { ...batch, series: record?.series ?? [], recentStudents: members };
}

export function createBatch(request: CreateBatchRequest): Batch {
  const details: Record<string, string[]> = {};
  if (request.name.trim().length < 5) details.name = ['Use at least 5 characters, for example “JEE 2027 · Nagpur”.'];
  else if (batchRecords().some((batch) => batch.name.toLowerCase() === request.name.trim().toLowerCase())) details.name = ['A batch with this name already exists.'];
  if (request.schedule.trim().length === 0) details.schedule = ['Write when the batch meets, for example “Mon to Sat, 7:00 am to 1:00 pm”.'];
  if (request.teacherName.trim().length === 0) details.teacherName = ['Enter the lead teacher.'];
  if (!/^\d{4}-\d{2}-\d{2}$/.test(request.startsOn)) details.startsOn = ['Choose the day the batch starts.'];
  if (!Number.isInteger(request.seats) || request.seats < 1 || request.seats > 500) details.seats = ['Enter between 1 and 500 seats.'];
  if (!Number.isFinite(request.feePerStudent) || request.feePerStudent < 0) details.feePerStudent = ['Enter the fee for one student. Use 0 if there is none.'];
  if (Object.keys(details).length > 0) throw invalid(details);

  const batch: Batch = {
    id: `bat-${String(100 + overlay().batches.created.length + 1)}`,
    name: request.name.trim(),
    exam: request.exam,
    schedule: request.schedule.trim(),
    teacherName: request.teacherName.trim(),
    seatsFilled: 0,
    seats: request.seats,
    feePerStudent: request.feePerStudent,
    startsOn: request.startsOn,
    avgAttendance: 0,
    avgPercentile: 0,
  };
  overlay().batches.created = [batch, ...overlay().batches.created];
  overlay().batches.seriesOf[batch.id] = request.seriesIds
    .map((seriesId) => findAdminSeries(seriesId))
    .filter((series): series is NonNullable<typeof series> => series !== undefined)
    .map((series) => ({ id: series.id, name: series.name }));
  persist();
  return batch;
}

export function addStudentsToBatch(batchId: Id, request: AddStudentsToBatchRequest): AddStudentsToBatchResult {
  const batch = withCounts().find((item) => item.id === batchId);
  if (!batch) {
    throw new ApiError(404, { code: 'BATCH_NOT_FOUND', message: 'We could not find this batch. It may have been closed.' });
  }
  const byEmail = new Map(allStudents().map((student) => [student.email.toLowerCase(), student] as const));
  const wanted = [...new Set(request.emails.map((email) => email.trim().toLowerCase()).filter((email) => email.length > 0))];
  const notFound: string[] = [];
  const alreadyInBatch: string[] = [];
  const toAdd: Student[] = [];
  for (const email of wanted) {
    const student = byEmail.get(email);
    if (!student) notFound.push(email);
    else if (student.batchId === batchId) alreadyInBatch.push(email);
    else toAdd.push(student);
  }
  const seatsLeft = batch.seats - batch.seatsFilled;
  if (toAdd.length > seatsLeft) {
    throw new ApiError(409, {
      code: 'BATCH_FULL',
      message: seatsLeft === 0 ? `${batch.name} is full.` : `${batch.name} has only ${seatsLeft} ${seatsLeft === 1 ? 'seat' : 'seats'} left, and you are adding ${toAdd.length}.`,
    });
  }
  for (const student of toAdd) {
    overlay().students.batchOf[student.id] = batchId;
    overlay().students.joinedOn[student.id] = daysFromToday(0);
  }
  persist();
  return { added: toAdd.length, notFound, alreadyInBatch };
}
