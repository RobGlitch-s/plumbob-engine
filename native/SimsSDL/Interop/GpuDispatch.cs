namespace SimsSDL.Interop;

public static unsafe partial class Sdl3Native
{
    // Only device, command and pass handles cross the dispatch boundary. Native pointers are aligned.
    internal static bool IsDirect3D11(nint handle) => OperatingSystem.IsWindows() && (handle & 1) != 0;
    private static nint Tagged(nint handle) => handle == 0 ? 0 : handle | 1;

    public static nint SDL_CreateGPUDevice(uint format_flags, bool debug_mode, string? name) =>
        OperatingSystem.IsWindows() && string.Equals(name, "direct3d11", StringComparison.OrdinalIgnoreCase)
            ? Tagged(D3D11.CreateGPUDevice())
            : SdlGpu.SDL_CreateGPUDevice(format_flags, debug_mode, name);

    public static void SDL_DestroyGPUDevice(nint device)
    {
        if (IsDirect3D11(device)) D3D11.DestroyGPUDevice(device - 1);
        else SdlGpu.SDL_DestroyGPUDevice(device);
    }

    public static bool SDL_ClaimWindowForGPUDevice(nint device, nint window) =>
        IsDirect3D11(device) ? D3D11.ClaimWindowForGPUDevice(device - 1, window) : SdlGpu.SDL_ClaimWindowForGPUDevice(device, window);

    public static void SDL_ReleaseWindowFromGPUDevice(nint device, nint window)
    {
        if (IsDirect3D11(device)) D3D11.ReleaseWindowFromGPUDevice(device - 1, window);
        else SdlGpu.SDL_ReleaseWindowFromGPUDevice(device, window);
    }

    public static uint SDL_GetGPUShaderFormats(nint device) =>
        IsDirect3D11(device) ? SDL_GPU_SHADERFORMAT_DXBC : SdlGpu.SDL_GetGPUShaderFormats(device);

    public static bool SDL_GPUTextureSupportsSampleCount(nint device, uint format, int sample_count) =>
        IsDirect3D11(device) ? D3D11.GPUTextureSupportsSampleCount(device - 1, format, sample_count) : SdlGpu.SDL_GPUTextureSupportsSampleCount(device, format, sample_count);

    public static bool SDL_WindowSupportsGPUSwapchainComposition(nint device, nint window, int swapchain_composition) =>
        IsDirect3D11(device) ? D3D11.WindowSupportsGPUSwapchainComposition(device - 1, window, swapchain_composition) : SdlGpu.SDL_WindowSupportsGPUSwapchainComposition(device, window, swapchain_composition);

    public static bool SDL_SetGPUSwapchainParameters(nint device, nint window, int swapchain_composition, int present_mode) =>
        IsDirect3D11(device) ? D3D11.SetGPUSwapchainParameters(device - 1, window, swapchain_composition, present_mode) : SdlGpu.SDL_SetGPUSwapchainParameters(device, window, swapchain_composition, present_mode);

    public static nint SDL_CreateGPUSampler(nint device, in SDL_GPUSamplerCreateInfo createinfo) =>
        IsDirect3D11(device) ? D3D11.CreateGPUSampler(device - 1, in createinfo) : SdlGpu.SDL_CreateGPUSampler(device, in createinfo);

    public static void SDL_ReleaseGPUSampler(nint device, nint sampler)
    {
        if (IsDirect3D11(device)) D3D11.ReleaseGPUSampler(device - 1, sampler);
        else SdlGpu.SDL_ReleaseGPUSampler(device, sampler);
    }

    public static nint SDL_CreateGPUShader(nint device, in SDL_GPUShaderCreateInfo createinfo) =>
        IsDirect3D11(device) ? D3D11.CreateGPUShader(device - 1, in createinfo) : SdlGpu.SDL_CreateGPUShader(device, in createinfo);

    public static void SDL_ReleaseGPUShader(nint device, nint shader)
    {
        if (IsDirect3D11(device)) D3D11.ReleaseGPUShader(device - 1, shader);
        else SdlGpu.SDL_ReleaseGPUShader(device, shader);
    }

    public static nint SDL_CreateGPUGraphicsPipeline(nint device, in SDL_GPUGraphicsPipelineCreateInfo createinfo) =>
        IsDirect3D11(device) ? D3D11.CreateGPUGraphicsPipeline(device - 1, in createinfo) : SdlGpu.SDL_CreateGPUGraphicsPipeline(device, in createinfo);

    public static void SDL_ReleaseGPUGraphicsPipeline(nint device, nint graphics_pipeline)
    {
        if (IsDirect3D11(device)) D3D11.ReleaseGPUGraphicsPipeline(device - 1, graphics_pipeline);
        else SdlGpu.SDL_ReleaseGPUGraphicsPipeline(device, graphics_pipeline);
    }

    public static nint SDL_CreateGPUTexture(nint device, in SDL_GPUTextureCreateInfo createinfo) =>
        IsDirect3D11(device) ? D3D11.CreateGPUTexture(device - 1, in createinfo) : SdlGpu.SDL_CreateGPUTexture(device, in createinfo);

    public static void SDL_ReleaseGPUTexture(nint device, nint texture)
    {
        if (IsDirect3D11(device)) D3D11.ReleaseGPUTexture(device - 1, texture);
        else SdlGpu.SDL_ReleaseGPUTexture(device, texture);
    }

    public static nint SDL_CreateGPUBuffer(nint device, in SDL_GPUBufferCreateInfo createinfo) =>
        IsDirect3D11(device) ? D3D11.CreateGPUBuffer(device - 1, in createinfo) : SdlGpu.SDL_CreateGPUBuffer(device, in createinfo);

    public static void SDL_ReleaseGPUBuffer(nint device, nint buffer)
    {
        if (IsDirect3D11(device)) D3D11.ReleaseGPUBuffer(device - 1, buffer);
        else SdlGpu.SDL_ReleaseGPUBuffer(device, buffer);
    }

    public static nint SDL_CreateGPUTransferBuffer(nint device, in SDL_GPUTransferBufferCreateInfo createinfo) =>
        IsDirect3D11(device) ? D3D11.CreateGPUTransferBuffer(device - 1, in createinfo) : SdlGpu.SDL_CreateGPUTransferBuffer(device, in createinfo);

    public static void SDL_ReleaseGPUTransferBuffer(nint device, nint transfer_buffer)
    {
        if (IsDirect3D11(device)) D3D11.ReleaseGPUTransferBuffer(device - 1, transfer_buffer);
        else SdlGpu.SDL_ReleaseGPUTransferBuffer(device, transfer_buffer);
    }

    public static nint SDL_MapGPUTransferBuffer(nint device, nint transfer_buffer, bool cycle) =>
        IsDirect3D11(device) ? D3D11.MapGPUTransferBuffer(device - 1, transfer_buffer, cycle) : SdlGpu.SDL_MapGPUTransferBuffer(device, transfer_buffer, cycle);

    public static void SDL_UnmapGPUTransferBuffer(nint device, nint transfer_buffer)
    {
        if (IsDirect3D11(device)) D3D11.UnmapGPUTransferBuffer(device - 1, transfer_buffer);
        else SdlGpu.SDL_UnmapGPUTransferBuffer(device, transfer_buffer);
    }

    public static nint SDL_AcquireGPUCommandBuffer(nint device) =>
        IsDirect3D11(device) ? Tagged(D3D11.AcquireGPUCommandBuffer(device - 1)) : SdlGpu.SDL_AcquireGPUCommandBuffer(device);

    public static nint SDL_BeginGPUCopyPass(nint command_buffer) =>
        IsDirect3D11(command_buffer) ? Tagged(D3D11.BeginGPUCopyPass(command_buffer - 1)) : SdlGpu.SDL_BeginGPUCopyPass(command_buffer);

    public static void SDL_EndGPUCopyPass(nint copy_pass)
    {
        if (IsDirect3D11(copy_pass)) D3D11.EndGPUCopyPass(copy_pass - 1);
        else SdlGpu.SDL_EndGPUCopyPass(copy_pass);
    }

    public static void SDL_UploadToGPUTexture(nint copy_pass, in SDL_GPUTextureTransferInfo source, in SDL_GPUTextureRegion destination, bool cycle)
    {
        if (IsDirect3D11(copy_pass)) D3D11.UploadToGPUTexture(copy_pass - 1, in source, in destination, cycle);
        else SdlGpu.SDL_UploadToGPUTexture(copy_pass, in source, in destination, cycle);
    }

    public static void SDL_UploadToGPUBuffer(nint copy_pass, in SDL_GPUTransferBufferLocation source, in SDL_GPUBufferRegion destination, bool cycle)
    {
        if (IsDirect3D11(copy_pass)) D3D11.UploadToGPUBuffer(copy_pass - 1, in source, in destination, cycle);
        else SdlGpu.SDL_UploadToGPUBuffer(copy_pass, in source, in destination, cycle);
    }

    public static void SDL_CopyGPUTextureToTexture(nint copy_pass, in SDL_GPUTextureLocation source, in SDL_GPUTextureLocation destination, uint w, uint h, uint d, bool cycle)
    {
        if (IsDirect3D11(copy_pass)) D3D11.CopyGPUTextureToTexture(copy_pass - 1, in source, in destination, w, h, d, cycle);
        else SdlGpu.SDL_CopyGPUTextureToTexture(copy_pass, in source, in destination, w, h, d, cycle);
    }

    public static void SDL_DownloadFromGPUTexture(nint copy_pass, in SDL_GPUTextureRegion source, in SDL_GPUTextureTransferInfo destination)
    {
        if (IsDirect3D11(copy_pass)) D3D11.DownloadFromGPUTexture(copy_pass - 1, in source, in destination);
        else SdlGpu.SDL_DownloadFromGPUTexture(copy_pass, in source, in destination);
    }

    public static bool SDL_WaitAndAcquireGPUSwapchainTexture(nint command_buffer, nint window, out nint swapchain_texture, out uint swapchain_texture_width, out uint swapchain_texture_height) =>
        IsDirect3D11(command_buffer) ? D3D11.WaitAndAcquireGPUSwapchainTexture(command_buffer - 1, window, out swapchain_texture, out swapchain_texture_width, out swapchain_texture_height) : SdlGpu.SDL_WaitAndAcquireGPUSwapchainTexture(command_buffer, window, out swapchain_texture, out swapchain_texture_width, out swapchain_texture_height);

    public static nint SDL_BeginGPURenderPass(nint command_buffer, SDL_GPUColorTargetInfo* color_target_infos, uint num_color_targets, SDL_GPUDepthStencilTargetInfo* depth_stencil_target_info) =>
        IsDirect3D11(command_buffer) ? Tagged(D3D11.BeginGPURenderPass(command_buffer - 1, color_target_infos, num_color_targets, depth_stencil_target_info)) : SdlGpu.SDL_BeginGPURenderPass(command_buffer, color_target_infos, num_color_targets, depth_stencil_target_info);

    public static void SDL_EndGPURenderPass(nint render_pass)
    {
        if (IsDirect3D11(render_pass)) D3D11.EndGPURenderPass(render_pass - 1);
        else SdlGpu.SDL_EndGPURenderPass(render_pass);
    }

    public static void SDL_BindGPUGraphicsPipeline(nint render_pass, nint graphics_pipeline)
    {
        if (IsDirect3D11(render_pass)) D3D11.BindGPUGraphicsPipeline(render_pass - 1, graphics_pipeline);
        else SdlGpu.SDL_BindGPUGraphicsPipeline(render_pass, graphics_pipeline);
    }

    public static void SDL_SetGPUScissor(nint render_pass, in SDL_Rect scissor)
    {
        if (IsDirect3D11(render_pass)) D3D11.SetGPUScissor(render_pass - 1, in scissor);
        else SdlGpu.SDL_SetGPUScissor(render_pass, in scissor);
    }

    public static void SDL_SetGPUViewport(nint render_pass, in SDL_GPUViewport viewport)
    {
        if (IsDirect3D11(render_pass)) D3D11.SetGPUViewport(render_pass - 1, in viewport);
        else SdlGpu.SDL_SetGPUViewport(render_pass, in viewport);
    }

    public static void SDL_PushGPUVertexUniformData(nint command_buffer, uint slot_index, nint data, uint length)
    {
        if (IsDirect3D11(command_buffer)) D3D11.PushGPUVertexUniformData(command_buffer - 1, slot_index, data, length);
        else SdlGpu.SDL_PushGPUVertexUniformData(command_buffer, slot_index, data, length);
    }

    public static void SDL_PushGPUFragmentUniformData(nint command_buffer, uint slot_index, nint data, uint length)
    {
        if (IsDirect3D11(command_buffer)) D3D11.PushGPUFragmentUniformData(command_buffer - 1, slot_index, data, length);
        else SdlGpu.SDL_PushGPUFragmentUniformData(command_buffer, slot_index, data, length);
    }

    public static void SDL_BindGPUVertexSamplers(nint render_pass, uint first_slot, SDL_GPUTextureSamplerBinding* texture_sampler_bindings, uint num_bindings)
    {
        if (IsDirect3D11(render_pass)) D3D11.BindGPUVertexSamplers(render_pass - 1, first_slot, texture_sampler_bindings, num_bindings);
        else SdlGpu.SDL_BindGPUVertexSamplers(render_pass, first_slot, texture_sampler_bindings, num_bindings);
    }

    public static void SDL_BindGPUVertexStorageBuffers(nint render_pass, uint first_slot, nint* storage_buffers, uint num_bindings)
    {
        if (IsDirect3D11(render_pass)) D3D11.BindGPUVertexStorageBuffers(render_pass - 1, first_slot, storage_buffers, num_bindings);
        else SdlGpu.SDL_BindGPUVertexStorageBuffers(render_pass, first_slot, storage_buffers, num_bindings);
    }

    public static void SDL_BindGPUFragmentSamplers(nint render_pass, uint first_slot, SDL_GPUTextureSamplerBinding* texture_sampler_bindings, uint num_bindings)
    {
        if (IsDirect3D11(render_pass)) D3D11.BindGPUFragmentSamplers(render_pass - 1, first_slot, texture_sampler_bindings, num_bindings);
        else SdlGpu.SDL_BindGPUFragmentSamplers(render_pass, first_slot, texture_sampler_bindings, num_bindings);
    }

    public static void SDL_DrawGPUPrimitives(nint render_pass, uint num_vertices, uint num_instances, uint first_vertex, uint first_instance)
    {
        if (IsDirect3D11(render_pass)) D3D11.DrawGPUPrimitives(render_pass - 1, num_vertices, num_instances, first_vertex, first_instance);
        else SdlGpu.SDL_DrawGPUPrimitives(render_pass, num_vertices, num_instances, first_vertex, first_instance);
    }

    public static void SDL_BlitGPUTexture(nint command_buffer, in SDL_GPUBlitInfo info)
    {
        if (IsDirect3D11(command_buffer)) D3D11.BlitGPUTexture(command_buffer - 1, in info);
        else SdlGpu.SDL_BlitGPUTexture(command_buffer, in info);
    }

    public static bool SDL_SubmitGPUCommandBuffer(nint command_buffer) =>
        IsDirect3D11(command_buffer) ? D3D11.SubmitGPUCommandBuffer(command_buffer - 1) : SdlGpu.SDL_SubmitGPUCommandBuffer(command_buffer);

    public static nint SDL_SubmitGPUCommandBufferAndAcquireFence(nint command_buffer) =>
        IsDirect3D11(command_buffer) ? D3D11.SubmitGPUCommandBufferAndAcquireFence(command_buffer - 1) : SdlGpu.SDL_SubmitGPUCommandBufferAndAcquireFence(command_buffer);

    public static bool SDL_WaitForGPUFences(nint device, bool wait_all, nint* fences, uint num_fences) =>
        IsDirect3D11(device) ? D3D11.WaitForGPUFences(device - 1, wait_all, fences, num_fences) : SdlGpu.SDL_WaitForGPUFences(device, wait_all, fences, num_fences);

    public static void SDL_ReleaseGPUFence(nint device, nint fence)
    {
        if (IsDirect3D11(device)) D3D11.ReleaseGPUFence(device - 1, fence);
        else SdlGpu.SDL_ReleaseGPUFence(device, fence);
    }

    private static partial class D3D11
    {
        private const string Library = "PlumbobD3D11";

        [LibraryImport(Library)]
        internal static partial nint CreateGPUDevice();

        [LibraryImport(Library)]
        internal static partial void DestroyGPUDevice(nint device);

        [LibraryImport(Library)]
        [return: MarshalAs(UnmanagedType.U1)]
        internal static partial bool ClaimWindowForGPUDevice(nint device, nint window);

        [LibraryImport(Library)]
        internal static partial void ReleaseWindowFromGPUDevice(nint device, nint window);

        [LibraryImport(Library)]
        [return: MarshalAs(UnmanagedType.U1)]
        internal static partial bool GPUTextureSupportsSampleCount(nint device, uint format, int sample_count);

        [LibraryImport(Library)]
        [return: MarshalAs(UnmanagedType.U1)]
        internal static partial bool WindowSupportsGPUSwapchainComposition(nint device, nint window, int swapchain_composition);

        [LibraryImport(Library)]
        [return: MarshalAs(UnmanagedType.U1)]
        internal static partial bool SetGPUSwapchainParameters(nint device, nint window, int swapchain_composition, int present_mode);

        [LibraryImport(Library)]
        internal static partial nint CreateGPUSampler(nint device, in SDL_GPUSamplerCreateInfo createinfo);

        [LibraryImport(Library)]
        internal static partial void ReleaseGPUSampler(nint device, nint sampler);

        [LibraryImport(Library)]
        internal static partial nint CreateGPUShader(nint device, in SDL_GPUShaderCreateInfo createinfo);

        [LibraryImport(Library)]
        internal static partial void ReleaseGPUShader(nint device, nint shader);

        [LibraryImport(Library)]
        internal static partial nint CreateGPUGraphicsPipeline(nint device, in SDL_GPUGraphicsPipelineCreateInfo createinfo);

        [LibraryImport(Library)]
        internal static partial void ReleaseGPUGraphicsPipeline(nint device, nint graphics_pipeline);

        [LibraryImport(Library)]
        internal static partial nint CreateGPUTexture(nint device, in SDL_GPUTextureCreateInfo createinfo);

        [LibraryImport(Library)]
        internal static partial void ReleaseGPUTexture(nint device, nint texture);

        [LibraryImport(Library)]
        internal static partial nint CreateGPUBuffer(nint device, in SDL_GPUBufferCreateInfo createinfo);

        [LibraryImport(Library)]
        internal static partial void ReleaseGPUBuffer(nint device, nint buffer);

        [LibraryImport(Library)]
        internal static partial nint CreateGPUTransferBuffer(nint device, in SDL_GPUTransferBufferCreateInfo createinfo);

        [LibraryImport(Library)]
        internal static partial void ReleaseGPUTransferBuffer(nint device, nint transfer_buffer);

        [LibraryImport(Library)]
        internal static partial nint MapGPUTransferBuffer(nint device, nint transfer_buffer, [MarshalAs(UnmanagedType.U1)] bool cycle);

        [LibraryImport(Library)]
        internal static partial void UnmapGPUTransferBuffer(nint device, nint transfer_buffer);

        [LibraryImport(Library)]
        internal static partial nint AcquireGPUCommandBuffer(nint device);

        [LibraryImport(Library)]
        internal static partial nint BeginGPUCopyPass(nint command_buffer);

        [LibraryImport(Library)]
        internal static partial void EndGPUCopyPass(nint copy_pass);

        [LibraryImport(Library)]
        internal static partial void UploadToGPUTexture(nint copy_pass, in SDL_GPUTextureTransferInfo source, in SDL_GPUTextureRegion destination, [MarshalAs(UnmanagedType.U1)] bool cycle);

        [LibraryImport(Library)]
        internal static partial void UploadToGPUBuffer(nint copy_pass, in SDL_GPUTransferBufferLocation source, in SDL_GPUBufferRegion destination, [MarshalAs(UnmanagedType.U1)] bool cycle);

        [LibraryImport(Library)]
        internal static partial void CopyGPUTextureToTexture(nint copy_pass, in SDL_GPUTextureLocation source, in SDL_GPUTextureLocation destination, uint w, uint h, uint d, [MarshalAs(UnmanagedType.U1)] bool cycle);

        [LibraryImport(Library)]
        internal static partial void DownloadFromGPUTexture(nint copy_pass, in SDL_GPUTextureRegion source, in SDL_GPUTextureTransferInfo destination);

        [LibraryImport(Library)]
        [return: MarshalAs(UnmanagedType.U1)]
        internal static partial bool WaitAndAcquireGPUSwapchainTexture(nint command_buffer, nint window, out nint swapchain_texture, out uint swapchain_texture_width, out uint swapchain_texture_height);

        [LibraryImport(Library)]
        internal static partial nint BeginGPURenderPass(nint command_buffer, SDL_GPUColorTargetInfo* color_target_infos, uint num_color_targets, SDL_GPUDepthStencilTargetInfo* depth_stencil_target_info);

        [LibraryImport(Library)]
        internal static partial void EndGPURenderPass(nint render_pass);

        [LibraryImport(Library)]
        internal static partial void BindGPUGraphicsPipeline(nint render_pass, nint graphics_pipeline);

        [LibraryImport(Library)]
        internal static partial void SetGPUScissor(nint render_pass, in SDL_Rect scissor);

        [LibraryImport(Library)]
        internal static partial void SetGPUViewport(nint render_pass, in SDL_GPUViewport viewport);

        [LibraryImport(Library)]
        internal static partial void PushGPUVertexUniformData(nint command_buffer, uint slot_index, nint data, uint length);

        [LibraryImport(Library)]
        internal static partial void PushGPUFragmentUniformData(nint command_buffer, uint slot_index, nint data, uint length);

        [LibraryImport(Library)]
        internal static partial void BindGPUVertexSamplers(nint render_pass, uint first_slot, SDL_GPUTextureSamplerBinding* texture_sampler_bindings, uint num_bindings);

        [LibraryImport(Library)]
        internal static partial void BindGPUVertexStorageBuffers(nint render_pass, uint first_slot, nint* storage_buffers, uint num_bindings);

        [LibraryImport(Library)]
        internal static partial void BindGPUFragmentSamplers(nint render_pass, uint first_slot, SDL_GPUTextureSamplerBinding* texture_sampler_bindings, uint num_bindings);

        [LibraryImport(Library)]
        internal static partial void DrawGPUPrimitives(nint render_pass, uint num_vertices, uint num_instances, uint first_vertex, uint first_instance);

        [LibraryImport(Library)]
        internal static partial void BlitGPUTexture(nint command_buffer, in SDL_GPUBlitInfo info);

        [LibraryImport(Library)]
        [return: MarshalAs(UnmanagedType.U1)]
        internal static partial bool SubmitGPUCommandBuffer(nint command_buffer);

        [LibraryImport(Library)]
        internal static partial nint SubmitGPUCommandBufferAndAcquireFence(nint command_buffer);

        [LibraryImport(Library)]
        [return: MarshalAs(UnmanagedType.U1)]
        internal static partial bool WaitForGPUFences(nint device, [MarshalAs(UnmanagedType.U1)] bool wait_all, nint* fences, uint num_fences);

        [LibraryImport(Library)]
        internal static partial void ReleaseGPUFence(nint device, nint fence);
    }

    private static partial class SdlGpu
    {
        [LibraryImport(LibraryName, StringMarshalling = StringMarshalling.Utf8)]
        public static partial nint SDL_CreateGPUDevice(
            uint format_flags,
            [MarshalAs(UnmanagedType.U1)] bool debug_mode,
            string? name);

        [LibraryImport(LibraryName)]
        public static partial void SDL_DestroyGPUDevice(nint device);

        [LibraryImport(LibraryName)]
        [return: MarshalAs(UnmanagedType.U1)]
        public static partial bool SDL_ClaimWindowForGPUDevice(nint device, nint window);

        [LibraryImport(LibraryName)]
        public static partial void SDL_ReleaseWindowFromGPUDevice(nint device, nint window);

        [LibraryImport(LibraryName)]
        public static partial uint SDL_GetGPUShaderFormats(nint device);

        [LibraryImport(LibraryName)]
        [return: MarshalAs(UnmanagedType.U1)]
        public static partial bool SDL_GPUTextureSupportsSampleCount(nint device, uint format, int sample_count);

        [LibraryImport(LibraryName)]
        [return: MarshalAs(UnmanagedType.U1)]
        public static partial bool SDL_WindowSupportsGPUSwapchainComposition(nint device, nint window, int swapchain_composition);

        [LibraryImport(LibraryName)]
        [return: MarshalAs(UnmanagedType.U1)]
        public static partial bool SDL_SetGPUSwapchainParameters(nint device, nint window, int swapchain_composition, int present_mode);

        [LibraryImport(LibraryName)]
        public static partial nint SDL_CreateGPUSampler(nint device, in SDL_GPUSamplerCreateInfo createinfo);

        [LibraryImport(LibraryName)]
        public static partial void SDL_ReleaseGPUSampler(nint device, nint sampler);

        [LibraryImport(LibraryName)]
        public static partial nint SDL_CreateGPUShader(nint device, in SDL_GPUShaderCreateInfo createinfo);

        [LibraryImport(LibraryName)]
        public static partial void SDL_ReleaseGPUShader(nint device, nint shader);

        [LibraryImport(LibraryName)]
        public static partial nint SDL_CreateGPUGraphicsPipeline(nint device, in SDL_GPUGraphicsPipelineCreateInfo createinfo);

        [LibraryImport(LibraryName)]
        public static partial void SDL_ReleaseGPUGraphicsPipeline(nint device, nint graphics_pipeline);

        [LibraryImport(LibraryName)]
        public static partial nint SDL_CreateGPUTexture(nint device, in SDL_GPUTextureCreateInfo createinfo);

        [LibraryImport(LibraryName)]
        public static partial void SDL_ReleaseGPUTexture(nint device, nint texture);

        [LibraryImport(LibraryName)]
        public static partial nint SDL_CreateGPUBuffer(nint device, in SDL_GPUBufferCreateInfo createinfo);

        [LibraryImport(LibraryName)]
        public static partial void SDL_ReleaseGPUBuffer(nint device, nint buffer);

        [LibraryImport(LibraryName)]
        public static partial nint SDL_CreateGPUTransferBuffer(nint device, in SDL_GPUTransferBufferCreateInfo createinfo);

        [LibraryImport(LibraryName)]
        public static partial void SDL_ReleaseGPUTransferBuffer(nint device, nint transfer_buffer);

        [LibraryImport(LibraryName)]
        public static partial nint SDL_MapGPUTransferBuffer(nint device, nint transfer_buffer, [MarshalAs(UnmanagedType.U1)] bool cycle);

        [LibraryImport(LibraryName)]
        public static partial void SDL_UnmapGPUTransferBuffer(nint device, nint transfer_buffer);

        [LibraryImport(LibraryName)]
        public static partial nint SDL_AcquireGPUCommandBuffer(nint device);

        [LibraryImport(LibraryName)]
        public static partial nint SDL_BeginGPUCopyPass(nint command_buffer);

        [LibraryImport(LibraryName)]
        public static partial void SDL_EndGPUCopyPass(nint copy_pass);

        [LibraryImport(LibraryName)]
        public static partial void SDL_UploadToGPUTexture(
            nint copy_pass,
            in SDL_GPUTextureTransferInfo source,
            in SDL_GPUTextureRegion destination,
            [MarshalAs(UnmanagedType.U1)] bool cycle);

        [LibraryImport(LibraryName)]
        public static partial void SDL_UploadToGPUBuffer(
            nint copy_pass,
            in SDL_GPUTransferBufferLocation source,
            in SDL_GPUBufferRegion destination,
            [MarshalAs(UnmanagedType.U1)] bool cycle);

        [LibraryImport(LibraryName)]
        public static partial void SDL_CopyGPUTextureToTexture(
            nint copy_pass,
            in SDL_GPUTextureLocation source,
            in SDL_GPUTextureLocation destination,
            uint w,
            uint h,
            uint d,
            [MarshalAs(UnmanagedType.U1)] bool cycle);

        [LibraryImport(LibraryName)]
        public static partial void SDL_DownloadFromGPUTexture(
            nint copy_pass,
            in SDL_GPUTextureRegion source,
            in SDL_GPUTextureTransferInfo destination);

        [LibraryImport(LibraryName)]
        [return: MarshalAs(UnmanagedType.U1)]
        public static partial bool SDL_WaitAndAcquireGPUSwapchainTexture(
            nint command_buffer,
            nint window,
            out nint swapchain_texture,
            out uint swapchain_texture_width,
            out uint swapchain_texture_height);

        [LibraryImport(LibraryName)]
        public static partial nint SDL_BeginGPURenderPass(
            nint command_buffer,
            SDL_GPUColorTargetInfo* color_target_infos,
            uint num_color_targets,
            SDL_GPUDepthStencilTargetInfo* depth_stencil_target_info);

        [LibraryImport(LibraryName)]
        public static partial void SDL_EndGPURenderPass(nint render_pass);

        [LibraryImport(LibraryName)]
        public static partial void SDL_BindGPUGraphicsPipeline(nint render_pass, nint graphics_pipeline);

        [LibraryImport(LibraryName)]
        public static partial void SDL_SetGPUScissor(nint render_pass, in SDL_Rect scissor);

        [LibraryImport(LibraryName)]
        public static partial void SDL_SetGPUViewport(nint render_pass, in SDL_GPUViewport viewport);

        [LibraryImport(LibraryName)]
        public static partial void SDL_PushGPUVertexUniformData(nint command_buffer, uint slot_index, nint data, uint length);

        [LibraryImport(LibraryName)]
        public static partial void SDL_PushGPUFragmentUniformData(nint command_buffer, uint slot_index, nint data, uint length);

        [LibraryImport(LibraryName)]
        public static partial void SDL_BindGPUVertexSamplers(nint render_pass, uint first_slot, SDL_GPUTextureSamplerBinding* texture_sampler_bindings, uint num_bindings);

        [LibraryImport(LibraryName)]
        public static partial void SDL_BindGPUVertexStorageBuffers(nint render_pass, uint first_slot, nint* storage_buffers, uint num_bindings);

        [LibraryImport(LibraryName)]
        public static partial void SDL_BindGPUFragmentSamplers(nint render_pass, uint first_slot, SDL_GPUTextureSamplerBinding* texture_sampler_bindings, uint num_bindings);

        [LibraryImport(LibraryName)]
        public static partial void SDL_DrawGPUPrimitives(nint render_pass, uint num_vertices, uint num_instances, uint first_vertex, uint first_instance);

        [LibraryImport(LibraryName)]
        public static partial void SDL_BlitGPUTexture(nint command_buffer, in SDL_GPUBlitInfo info);

        [LibraryImport(LibraryName)]
        [return: MarshalAs(UnmanagedType.U1)]
        public static partial bool SDL_SubmitGPUCommandBuffer(nint command_buffer);

        [LibraryImport(LibraryName)]
        public static partial nint SDL_SubmitGPUCommandBufferAndAcquireFence(nint command_buffer);

        [LibraryImport(LibraryName)]
        [return: MarshalAs(UnmanagedType.U1)]
        public static partial bool SDL_WaitForGPUFences(nint device, [MarshalAs(UnmanagedType.U1)] bool wait_all, nint* fences, uint num_fences);

        [LibraryImport(LibraryName)]
        public static partial void SDL_ReleaseGPUFence(nint device, nint fence);
    }
}
