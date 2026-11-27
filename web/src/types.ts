export interface AuthResponse {
  token: string;
  email: string;
  refreshToken: string;
  expiresAt: string;
}

export interface DailyReviewActivity {
  date: string;
  count: number;
}

export interface DashboardStats {
  totalCollections: number;
  totalCards: number;
  dueToday: number;
  masteredCards: number;
  learningCards: number;
  newCards: number;
  reviewedToday: number;
  currentStreak: number;
  longestStreak: number;
  dailyActivity: DailyReviewActivity[];
}

export interface CollectionSummary {
  id: number;
  name: string;
  description: string | null;
  color: string;
  totalCount: number;
  dueTodayCount: number;
  masteredCount: number;
  learningCount: number;
  newCount: number;
  createdAt: string;
  updatedAt: string;
}

export interface TagCount {
  tag: string;
  count: number;
}

export interface CollectionDashboard {
  id: number;
  collectionName: string;
  description: string | null;
  color: string;
  totalCards: number;
  newCards: number;
  dueToday: number;
  masteredCards: number;
  learningCards: number;
  topTags: TagCount[];
}

export interface FlashcardItem {
  id: number;
  question: string;
  answer: string;
  hint: string | null;
  explanation: string | null;
  tags: string[];
  collectionId: number;
  collectionName: string | null;
  interval: number;
  easeFactor: number;
  stability: number;
  difficulty: number;
  repetitions: number;
  lapses: number;
  nextReview: string;
  lastReviewedAt: string | null;
  createdAt: string;
}

export interface IntervalPreview {
  againDays: number;
  againLabel: string;
  hardDays: number;
  hardLabel: string;
  goodDays: number;
  goodLabel: string;
  easyDays: number;
  easyLabel: string;
}

export interface StudyCard {
  id: number;
  question: string;
  answer: string;
  hint: string | null;
  explanation: string | null;
  tags: string[];
  collectionId: number;
  collectionName: string;
  collectionColor: string;
  interval: number;
  repetitions: number;
  lapses: number;
  nextReview: string;
  fsrsPreview: IntervalPreview;
  sm2Preview: IntervalPreview;
}

export interface ReviewResponse {
  message: string;
  cardId: number;
  algorithm: string;
  interval: number;
  easeFactor: number;
  stability: number;
  difficulty: number;
  repetitions: number;
  lapses: number;
  nextReview: string;
}

export interface AiExplainResponse {
  explanation: string;
  mnemonic: string;
  example: string;
  keyTakeaways: string[];
  saved: boolean;
}

export interface ImportResultResponse {
  importedCount: number;
  skippedCount: number;
  warnings: string[];
  cards: FlashcardItem[];
}
