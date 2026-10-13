// Shared TS DTOs mirrored from backend Contracts (specs/01 §4).

export type UserRole = 'Reader' | 'Admin';
export type BookStatus = 'Available' | 'OnLoan' | 'InCataloguing' | 'Retired';
export type ReadingItemStatus = 'WantToRead' | 'Reading' | 'Finished' | 'Paused';
export type BookSortBy = 'relevance' | 'title' | 'publishedYear' | 'rating';

export interface ApiError {
  code: string;
  message: string;
  details?: Record<string, string[]>;
}

export interface EnvelopeMeta {
  requestId: string;
  page?: number;
  pageSize?: number;
  totalCount?: number;
  totalPages?: number;
}

export interface ApiResponseEnvelope<T> {
  success: boolean;
  data: T | null;
  error: ApiError | null;
  meta: EnvelopeMeta;
}

export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
}

export interface AuthorDto { id: string; fullName: string; sortName: string; biography?: string; }
export interface GenreDto { id: string; name: string; }

export interface BookSummaryDto {
  id: string;
  title: string;
  subtitle?: string;
  coverUrl?: string;
  publishedYear?: number;
  status: BookStatus;
  averageRating?: number;
  reviewCount: number;
  authors: AuthorDto[];
  genres: GenreDto[];
}

export interface BookDto extends BookSummaryDto {
  isbn?: string;
  description?: string;
  language: string;
  pageCount?: number;
  copiesTotal: number;
  copiesOnLoan: number;
  createdAt: string;
  updatedAt: string;
}

export interface BookQuery {
  page?: number;
  pageSize?: number;
  query?: string;
  genre?: string;
  authorId?: string;
  status?: BookStatus;
  sortBy?: BookSortBy;
  sortDir?: 'asc' | 'desc';
  publishedYearFrom?: number;
  publishedYearTo?: number;
}

export interface ReadingListDto {
  id: string;
  name: string;
  description?: string;
  isPublic: boolean;
  ownerId: string;
  itemCount: number;
  createdAt: string;
  updatedAt: string;
}

export interface ReadingListItemDto {
  id: string;
  bookId: string;
  book: BookSummaryDto;
  position: number;
  note?: string;
  status: ReadingItemStatus;
  addedAt: string;
}

export interface ReviewDto {
  id: string;
  bookId: string;
  user: { id: string; displayName: string };
  rating: number;
  title?: string;
  body?: string;
  isPublished: boolean;
  createdAt: string;
  updatedAt: string;
}

export interface AuthUserDto { id: string; email: string; displayName: string; role: UserRole; }
export interface AuthResponseDto { accessToken: string; user: AuthUserDto; expiresAtUtc: string; }
export interface LoginRequestDto { email: string; password: string; }
export interface RegisterRequestDto { email: string; displayName: string; password: string; }

export interface AdminStatsDto {
  totalBooks: number;
  totalReviews: number;
  totalReadingLists: number;
  totalListItems: number;
  reviewsLast7Days: number;
  itemsAddedLast7Days: number;
}
