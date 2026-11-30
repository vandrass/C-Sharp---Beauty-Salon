export interface SalonService {
  id: string;
  name: string;
  description: string | null;
  durationMinutes: number;
  price: number;
  isArchived: boolean;
  version: number;
  updatedAt: string;
}

export interface SaveServiceRequest {
  name: string;
  description: string | null;
  durationMinutes: number;
  price: number;
}

/** Mirrors the backend domain rules so users get instant feedback (the API still validates). */
export const SERVICE_RULES = {
  nameMaxLength: 100,
  descriptionMaxLength: 1000,
  minDuration: 5,
  maxDuration: 600,
  durationStep: 5,
  maxPrice: 100_000,
} as const;
