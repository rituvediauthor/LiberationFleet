export interface EmergencyRequestListItem {
  id: number;
  crewId?: number;
  crewName?: string;
  requesterUserId: number;
  requesterUsername: string;
  purposePreview: string;
  amountNeeded: number;
  amountFulfilled: number;
  amountReceived?: number;
  amountSplitCommitted?: number;
  amountUncovered?: number;
  amountRemaining: number;
  createdAt: string;
}

export interface EmergencyRequestListResponse {
  success: boolean;
  message: string;
  items: EmergencyRequestListItem[];
}

export interface EmergencyPlatform {
  platformId: number;
  platformName: string;
  handle: string;
  isPreferred: boolean;
  isSharedWithViewer: boolean;
}

export interface EmergencyPlatformAccount {
  platformId: number;
  name: string;
  handle: string;
}

export interface EmergencyMiddlemanOption {
  userId: number;
  username: string;
  commonPlatformIds: number[];
  platformAccounts?: EmergencyPlatformAccount[];
}

export interface EmergencyRequestDetail {
  id: number;
  crewId?: number;
  crewName?: string;
  requesterUserId: number;
  requesterUsername: string;
  purpose: string;
  amountNeeded: number;
  amountFulfilled: number;
  amountReceived?: number;
  amountSplitCommitted?: number;
  amountUncovered?: number;
  amountRemaining: number;
  status: string;
  createdAt: string;
  commonPlatforms: EmergencyPlatform[];
  middlemanOptions: EmergencyMiddlemanOption[];
  isSelfRequest: boolean;
  canViewerSplitCycle: boolean;
  viewerSplitMaxAmount: number;
  splitAvailabilityMessage: string;
}

export interface EmergencyRequestDetailResponse {
  success: boolean;
  message: string;
  request: EmergencyRequestDetail | null;
}

export interface EmergencyRequestOperationResponse {
  success: boolean;
  message: string;
  requestId: number;
}
